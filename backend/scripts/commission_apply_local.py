"""One-off, explicitly approved upgrade of LOCAL Windows MIS on port 5432 only.

Does not accept arbitrary targets. Requires the verified fresh restored backup,
unchanged source data/history, and the exact previously rehearsed SQL checksum.
No production support, resets, seeding outside EF migrations, or automatic rollback.
"""
import hashlib
import json
import subprocess

import commission_upgrade_copy as copy

FOLDER = copy.ROOT / '.runtime/commission-local-upgrade-20261205'
REHEARSAL = copy.ROOT / '.runtime/commission-upgrade-20261205-verified'
SQL_HASH = '1aafa13a8bcf432454804066b82c382d9955b049f2755ab142ae30efc67e5f84'
PENDING = ['20261115202522_AddActScorePeriods', '20261115204454_AddBankTargets',
           '20261120130000_AllowPartialClaimReceipts', '20261130133429_UnifiedCommissionManagement']


def main():
    config = copy.source_config()
    assert config['port'] == 5432 and config['dbname'] == 'MIS'
    baseline = copy.read_json(FOLDER/'before.json')
    metadata = copy.read_json(FOLDER/'metadata.json')
    previous = copy.read_json(REHEARSAL/'metadata.json')
    assert metadata['migrations'] == previous['migrations'], 'Migration history changed: review required'
    assert baseline == copy.read_json(REHEARSAL/'before.json'), 'Source records changed: re-rehearsal required'
    assert hashlib.sha256((FOLDER/'MIS.backup').read_bytes()).hexdigest() == metadata['backupSha256']
    script = REHEARSAL/'upgrade.sql'
    assert hashlib.sha256(script.read_bytes()).hexdigest() == SQL_HASH, 'Reviewed SQL changed'
    restored = dict(host='127.0.0.1',port=55439,dbname='mis_local_restore_20261205',user='workspace_test')
    with copy.connect(restored) as conn:
        assert copy.manifest(conn, baseline) == baseline, 'Fresh backup restore does not match'
    with copy.connect(config) as conn:
        identity = conn.execute("SELECT current_database(),host(inet_server_addr()),inet_server_port(),current_setting('data_directory')").fetchone()
        assert identity[0] == 'MIS' and identity[1] in ('::1','127.0.0.1') and identity[2] == 5432
        assert identity[3].replace('\\','/').lower() == 'c:/program files/postgresql/18/data'
        assert copy.manifest(conn, baseline) == baseline, 'Source changed after fresh backup'
        # No application writer should be using the target during the maintenance window.
        others = conn.execute("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND backend_type='client backend' AND pid<>pg_backend_pid()").fetchone()[0]
        assert others == 0, 'Other local MIS sessions exist; stop application writers first'
    preflight = dict(target=dict(database=identity[0],address=identity[1],port=identity[2],dataDirectory=identity[3]),
        restoredBackupVerified=True,sourceUnchanged=True,sqlSha256=SQL_HASH,pending=PENDING)
    (FOLDER/'preflight.json').write_text(json.dumps(preflight,indent=2),encoding='utf-8')
    env = copy.pg_environment(config)
    env['PGOPTIONS'] = '-c lock_timeout=10000 -c statement_timeout=120000'
    with (FOLDER/'apply-local.log').open('w',encoding='utf-8') as log:
        subprocess.run([str(copy.PG/'psql.exe'),'-X','-v','ON_ERROR_STOP=1','-f',str(script)],
                       env=env,stdout=log,stderr=log,check=True)
    with copy.connect(config) as conn:
        after = copy.manifest(conn,baseline)
        changes = [k for k in baseline if after.get(k)!=baseline[k]]
        assert changes == ['public.__EFMigrationsHistory'], changes
        migrations = [x[0] for x in conn.execute('SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1')]
        assert migrations == metadata['migrations']+PENDING
        counts = dict(conn.execute('SELECT "Kind",count(*) FROM "CommissionRateVersions" GROUP BY "Kind"').fetchall())
        assert counts == dict(DISTRIBUTION=30,BANK=7,TAX=1)
        assert conn.execute('SELECT count(*) FROM "CommissionRateVersions" WHERE "Kind"=\'TAX\' AND "Tax"=2').fetchone()[0] == 1
        assert conn.execute('SELECT count(*) FROM "AccountingBookEntries" WHERE "AdvanceClassification" IS NOT NULL').fetchone()[0] == 0
        assert conn.execute('SELECT count(*) FROM "CommissionRateVersions" WHERE "Kind"=\'DISTRIBUTION\' AND "Company"=40').fetchone()[0] == 0
        assert conn.execute('SELECT count(*) FROM (SELECT "FamilyId","Version" FROM "CommissionRateVersions" GROUP BY 1,2 HAVING count(*)>1) r').fetchone()[0] == 0
        assert conn.execute('SELECT count(*) FROM "AccountingCommissionRules"').fetchone()[0] == 2
    result=dict(originalTablesChecked=len(baseline),originalRecords=sum(x['count'] for x in baseline.values()),
                changedOriginalTables=changes,loadedRules=counts,legacyRules=2,historicalAdvancesClassified=0,
                duplicateVersions=0,woffDistribution='UNCONFIGURED',applied=PENDING)
    (FOLDER/'result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(result,indent=2))


if __name__=='__main__': main()
