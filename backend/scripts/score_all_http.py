"""Actual local HTTP and browser checks, restricted to the isolated Score database."""
import json
import os
import subprocess
import time
from collections import Counter
import urllib.error
from pathlib import Path
import commission_upgrade_copy as copy
from commission_upgrade_verify import credentials, request
from score_all_copy import OUT, TARGET

API = 'http://127.0.0.1:5196/api'
BUILD = copy.ROOT / '_buildcheck/score-all'

def main():
    # Local output-only config takes precedence over any inherited development settings.
    config = {
        'ConnectionStrings': {'DefaultConnection': f'Host=127.0.0.1;Port=55447;Database={TARGET["dbname"]};Username=workspace_test'},
        'MIS': {'SkipStartupDatabaseChanges': True},
        'Jwt': {'Issuer': 'MIS.IsolatedUpgrade', 'Audience': 'MIS.IsolatedFrontend'},
        'Cors': {'AllowedOrigins': ['http://127.0.0.1:5197']},
        'HrFiles': {'RootPath': str(OUT/'files')},
        'Collections': {'ActScoring': {'Enabled': False}}
    }
    (BUILD/'appsettings.Local.json').write_text(json.dumps(config), encoding='utf-8')
    actor, token = credentials(TARGET)
    env = os.environ.copy()
    env['ASPNETCORE_ENVIRONMENT'] = 'Development'
    api_log = (OUT/'api.log').open('w', encoding='utf-8')
    api = subprocess.Popen(['dotnet', str(BUILD/'MIS.API.dll'), '--urls', 'http://127.0.0.1:5196'],
                           cwd=BUILD, env=env, stdout=api_log, stderr=api_log, creationflags=subprocess.CREATE_NO_WINDOW)
    ui = None
    try:
        def get(path): return request(token, path, api=API)
        for _ in range(40):
            try:
                organizations = get('/collections/score/organizations'); break
            except Exception:
                if api.poll() is not None: raise RuntimeError('Isolated API failed; see api.log')
                time.sleep(.5)
        else: raise RuntimeError('API readiness timeout')
        original_organizations = [
            {'id': org['id'], 'code': org['code']}
            for org in organizations if not org['code'].startswith('SCORE-')
        ]
        original_codes = [org['code'] for org in original_organizations]
        configuration = get('/collections/configuration')
        total_portfolios = 0
        organization_hierarchies = []
        for org in organizations:
            portfolios = get(f'/collections/score/organizations/{org["id"]}/portfolios')
            configured = [p for p in configuration['portfolios'] if p['organizationId'] == org['id']]
            score_by_id = {p['id']: p for p in portfolios}
            config_by_id = {p['id']: p for p in configured}
            assert score_by_id.keys() == config_by_id.keys(), f'Configuration/Score portfolio mismatch for {org["code"]}'
            for portfolio_id, score_portfolio in score_by_id.items():
                configured_portfolio = config_by_id[portfolio_id]
                assert (score_portfolio['primaryClassification'], score_portfolio['subClassification']) == (
                    configured_portfolio['primaryClassification'], configured_portfolio['subClassification']
                ), f'Classification mismatch for {org["code"]}/{portfolio_id}'
            organization_hierarchies.append({
                'organization': org['code'],
                'classifications': sorted(
                    f'{p["primaryClassification"] or "GENERAL"}-{p["subClassification"] or "UNCLASSIFIED"}'
                    for p in portfolios
                ),
            })
            for p in portfolios:
                kind = p['primaryClassification'] or 'GENERAL'
                scope = f'/collections/score/organizations/{org["id"]}/{kind}/portfolios/{p["id"]}'
                dashboard = get(scope+'?reportingPeriod=2026-11')
                assert len(dashboard['buckets']) == 6
                assert dashboard['portfolio']['id'] == p['id']
                get(scope+'/periods'); get(scope+'/source?reportingPeriod=2026-11')
                total_portfolios += 1
        scopes = json.loads((OUT/'files/test-scopes.json').read_text())
        for s in scopes:
            path = f'/collections/score/organizations/{s["organizationId"]}/ACT/portfolios/{s["portfolioId"]}'
            dashboard = get(path+'?reportingPeriod=2026-11')
            assert dashboard['summary']['paid'] == 16
            assert next(b for b in dashboard['buckets'] if b['code']=='BKT2')['score'] == 21.6
            assert get(path+'?reportingPeriod=2026-12')['summary']['paid'] is None
        # Browser uses real HTTP against this process, never mocked score responses.
        env.update(VITE_API_URL=API, MIS_SCORE_API=API, MIS_SCORE_TOKEN=token, MIS_SCORE_ACTOR=actor,
                   MIS_SCORE_SCOPES=json.dumps(scopes), MIS_SCORE_ORIGINAL_ORGANIZATIONS=json.dumps(original_organizations),
                   MIS_SCORE_OUT=str(OUT))
        ui_log = (OUT/'ui.log').open('w', encoding='utf-8')
        ui = subprocess.Popen(['node', str(copy.ROOT/'frontend/node_modules/vite/bin/vite.js'), '--host', '127.0.0.1', '--port', '5197', '--strictPort'],
                              cwd=copy.ROOT/'frontend', env=env, stdout=ui_log, stderr=ui_log, creationflags=subprocess.CREATE_NO_WINDOW)
        subprocess.run(['node','frontend/scripts/score-all.browser.cjs'],cwd=copy.ROOT,env=env,check=True)
        # Every original row must remain byte-for-byte canonically equal; only synthetic rows may be added.
        before = json.loads((OUT/'source-before.json').read_text())
        changed = []
        with copy.connect(copy.source_config()) as source, copy.connect(TARGET) as tested:
            assert copy.manifest(source) == before, 'Source database changed during verification'
            for key, table in before.items():
                schema, name = key.split('.',1)
                original = Counter(copy.row_hashes(source,schema,name,table['columns']))
                after = Counter(copy.row_hashes(tested,schema,name,table['columns']))
                if original-after: changed.append(key)
        assert not changed, changed
        result = dict(originalOrganizations=original_codes, organizationHierarchies=organization_hierarchies,
                      httpOrganizations=len(organizations), httpPortfolios=total_portfolios,
                      syntheticScopes=len(scopes), preservedOriginalTables=len(before), modifiedOriginalRows=0, sourceUnchanged=True)
        (OUT/'http-results.json').write_text(json.dumps(result,indent=2))
        print(json.dumps(result))
    finally:
        if ui is not None: ui.terminate(); ui.wait(timeout=15)
        api.terminate(); api.wait(timeout=15)

if __name__ == '__main__': main()
