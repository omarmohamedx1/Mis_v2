"""Make a NEW isolated local Score test database; never restore over an existing DB."""
import json
import subprocess
from pathlib import Path
import commission_upgrade_copy as copy
import psycopg
from psycopg import sql

ROOT = copy.ROOT
OUT = ROOT / '.runtime/score-all'
TARGET = dict(host='127.0.0.1', port=55447, dbname='mis_score_validation_20261211', user='workspace_test', connect_timeout=5)

def main():
    OUT.mkdir(exist_ok=True)
    source = copy.source_config()  # refuses non-loopback or any DB other than local MIS
    with copy.connect(source) as conn:
        snapshot = conn.execute('SELECT pg_export_snapshot()').fetchone()[0]
        env = copy.pg_environment(source)
        env['PGOPTIONS'] = '-c default_transaction_read_only=on'
        subprocess.run([str(copy.PG/'pg_dump.exe'), '--format=custom', '--snapshot='+snapshot,
                        '--file='+str(OUT/'source.backup')], env=env, check=True)
        (OUT/'source-before.json').write_text(json.dumps(copy.manifest(conn), indent=2), encoding='utf-8')
    with psycopg.connect(**dict(TARGET, dbname='postgres'), autocommit=True) as conn:
        conn.execute(sql.SQL('CREATE DATABASE {}').format(sql.Identifier(TARGET['dbname'])))
    with (OUT/'restore.log').open('w') as log:
        subprocess.run([str(copy.PG/'pg_restore.exe'), '--exit-on-error', '--no-owner', '--no-privileges',
                        '--dbname='+TARGET['dbname'], str(OUT/'source.backup')], env=copy.pg_environment(TARGET),
                       stdout=log, stderr=log, check=True)
    with copy.connect(TARGET) as conn:
        after = copy.manifest(conn)
    before = json.loads((OUT/'source-before.json').read_text())
    assert before == after, 'Copy differs from source snapshot'
    print(json.dumps(dict(database=TARGET['dbname'], tables=len(before), originalRows=sum(t['count'] for t in before.values()), identical=True)))

if __name__ == '__main__':
    main()
