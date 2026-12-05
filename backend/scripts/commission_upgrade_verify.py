"""Read-only actual-API/workbook/browser checks against the upgraded local copy."""
import base64
import hashlib
import hmac
import io
import json
import math
import os
from pathlib import Path
import subprocess
import time
import urllib.request
import urllib.error

import commission_upgrade_copy as copy

TARGET = dict(host='127.0.0.1', port=55439, dbname='mis_upgrade_20261205', user='workspace_test')
API = 'http://127.0.0.1:5189/api'
OUT = copy.ROOT / '.runtime/commission-upgrade-20261205-verified'


def credentials(target=TARGET):
    with copy.connect(target) as conn:
        actor, version = conn.execute('SELECT "Id","AccessVersion" FROM "Users" WHERE "IsActive" ORDER BY "Id" LIMIT 1').fetchone()
        key = conn.execute('SELECT "Value" FROM "RuntimeSettings" WHERE "Key"=\'Jwt:SecretKey\'').fetchone()[0]
    encode = lambda x: base64.urlsafe_b64encode(json.dumps(x).encode()).decode().rstrip('=')
    payload = dict(sub=str(actor), role='Admin', permission='*', access_version=str(version),
                   iss='MIS.IsolatedUpgrade', aud='MIS.IsolatedFrontend', exp=int(time.time())+3600)
    unsigned = encode(dict(alg='HS256', typ='JWT')) + '.' + encode(payload)
    signature = base64.urlsafe_b64encode(hmac.new(key.encode(), unsigned.encode(), hashlib.sha256).digest()).decode().rstrip('=')
    return str(actor), unsigned + '.' + signature


def request(token, path, data=None, method=None, api=API):
    headers = {'Authorization': 'Bearer '+token, 'Accept-Language': 'en'}
    if data is not None:
        data = json.dumps(data).encode()
        headers['Content-Type'] = 'application/json'
    req = urllib.request.Request(api+path, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=60) as response:
            raw = response.read()
            return json.loads(raw) if 'json' in response.headers.get('Content-Type', '') and raw else raw
    except urllib.error.HTTPError as error:
        # Avoid dumping client/employee payloads or credentials to logs.
        raise RuntimeError(f'{req.method} {path}: HTTP {error.code}; {error.read().decode()[:500]}') from None


def main():
    import openpyxl
    actor, token = credentials()
    checks = []
    rules = request(token, '/accounting/commissions/rules')
    assert [sum(r['kind'] == k for r in rules) for k in ['DISTRIBUTION', 'BANK', 'TAX']] == [30, 7, 1]
    workbook_path = Path(os.environ.get('MIS_COMMISSION_WORKBOOK_PATH', 'C:/Users/I Seven/Downloads/العمولات.xlsx'))
    workbook = openpyxl.load_workbook(workbook_path, data_only=True)
    for row in list(workbook.worksheets[0].values)[1:31]:
        original = [v*100 for v in row[:5]]
        rule = next(r for r in rules if r['kind'] == 'DISTRIBUTION' and math.isclose(r['company'], original[0], rel_tol=0, abs_tol=1e-10))
        assert all(math.isclose(rule[k], v, rel_tol=0, abs_tol=1e-10)
                   for k, v in zip(['company','collector','supervisor','owner','manager'], original))
    for row in list(workbook.worksheets[1].values)[1:8]:
        rule = next(r for r in rules if r['kind'] == 'BANK' and r['bucket'].upper() == row[6].upper())
        assert math.isclose(rule['company'], row[5]*100, rel_tol=0, abs_tol=1e-10)
        assert rule['flatTarget'] == (row[7]*100 if row[7] is not None else None)
    assert next(r for r in rules if r['kind'] == 'TAX')['tax'] == 2
    checks.append('Workbook: all 30 distributions, 7 bank/Flat-Target rules, 2% tax match; no writes/rounding')
    inherited = request(token, '/accounting/commissions/rules/distributions')
    assert [sum(r['status'] == k for r in inherited) for k in ['INHERITED','UNCONFIGURED']] == [6,1]
    assert next(r for r in inherited if r['status'] == 'UNCONFIGURED')['collector'] is None
    checks.append('Six inherited bank distributions; W.Off 40 remains unconfigured')
    for path in ['/accounting/commissions/recipients', '/accounting/commissions/advances',
                 '/hr/employees?page=1&pageSize=20', '/legal/dashboard', '/legal/clients',
                 '/data-entry/dashboard', '/data-entry/clients', '/banks',
                 '/accounting/book/entries?from=2000-01-01&to=2100-12-31',
                 '/accounting/book/summary?from=2000-01-01&to=2100-12-31',
                 '/accounting/book/profit-loss?from=2000-01-01&to=2100-12-31']:
        request(token, path)
        checks.append('HTTP 200 '+path.split('?')[0])
    for category in ['COLLECTOR','SUPERVISOR','OWNER','MANAGER']:
        request(token, '/accounting/commissions?from=2000-01-01&to=2100-12-31&category='+category)
        request(token, '/accounting/commissions/automatic/preview', dict(year=2026,month=12,category=category))
        checks.append(category+' report and automatic preview: HTTP 200')
    for kind in ['rules','banks','records','template']:
        raw = request(token, '/accounting/commissions/export/'+kind+'?from=2000-01-01&to=2100-12-31')
        excel = openpyxl.load_workbook(io.BytesIO(raw))
        assert excel.sheetnames
        checks.append(kind+' actual XLSX export opens successfully')
    env = os.environ.copy()
    env.update(MIS_TEST_USER_ID=actor, MIS_TEST_ACCESS_TOKEN=token,
               MIS_PLAYWRIGHT_MODULE=str(copy.ROOT/'.runtime/ui-tests/node_modules/playwright'),
               MIS_TEST_CHROME=str(Path(os.environ['LOCALAPPDATA'])/'Google/Chrome/Application/chrome.exe'))
    with (OUT/'browser.log').open('w', encoding='utf-8') as log:
        subprocess.run(['node', 'frontend/scripts/commission-settings-regression.browser.cjs'],
                       cwd=copy.ROOT, env=env, stdout=log, stderr=log, check=True)
    checks.append('Actual Chrome: five tabs x four categories x two languages, refresh and failure recovery')
    (OUT/'api-verification.json').write_text(json.dumps(dict(passed=checks), indent=2), encoding='utf-8')
    print(json.dumps(dict(passed=checks), indent=2))


if __name__ == '__main__':
    main()
