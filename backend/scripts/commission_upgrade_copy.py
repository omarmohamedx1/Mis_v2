"""Local-only backup/copy/preservation checks. Never migrates or writes to the source.

Requires psycopg and PostgreSQL tools. Artifacts contain financial data: keep them
outside version control. Upgrade the resulting copy separately with reviewed EF SQL.
"""
import argparse
from collections import Counter
import datetime
import decimal
import hashlib
import json
import os
from pathlib import Path
import subprocess

PG = Path(os.environ.get('MIS_PG_BIN', 'C:/Program Files/PostgreSQL/18/bin'))
os.environ['PATH'] = str(PG) + os.pathsep + os.environ['PATH']
if os.name == 'nt':
    _dll = os.add_dll_directory(str(PG))
import psycopg
from psycopg import sql
from psycopg.types.json import set_json_loads
set_json_loads(lambda value: json.loads(value, parse_float=decimal.Decimal))
ROOT = Path(__file__).resolve().parents[2]


def read_json(path):
    return json.loads(Path(path).read_text(encoding='utf-8-sig'))


def source_config():
    api = ROOT / 'backend/MIS.API'
    config = read_json(api / 'appsettings.json')['ConnectionStrings']['DefaultConnection']
    dev = api / 'appsettings.Development.json'
    if dev.exists():
        config = read_json(dev).get('ConnectionStrings', {}).get('DefaultConnection', config)
    secrets = Path(os.environ['APPDATA']) / 'Microsoft/UserSecrets/25f6b551-8b09-4851-875a-15faaf64ea78/secrets.json'
    if secrets.exists():
        config = read_json(secrets).get('ConnectionStrings:DefaultConnection', config)
    config = os.environ.get('ConnectionStrings__DefaultConnection', config)
    local = api / 'appsettings.Local.json'
    if local.exists():
        config = read_json(local).get('ConnectionStrings', {}).get('DefaultConnection', config)
    values = dict((k.strip().lower(), v.strip()) for k, v in
                  (part.split('=', 1) for part in config.split(';') if '=' in part))
    if values['host'] not in ('localhost', '127.0.0.1') or values['database'] != 'MIS':
        raise RuntimeError('Expected the explicitly authorized localhost MIS database; refusing another source')
    return dict(host=values['host'], port=int(values.get('port', 5432)), dbname=values['database'],
                user=values['username'], password=values.get('password'), connect_timeout=5)


def connect(config):
    # Every connection used for inspection is read-only, including the copy.
    return psycopg.connect(**config, options='-c default_transaction_read_only=on -c timezone=UTC')


def canonical(value):
    if isinstance(value, bool) or value is None:
        return value
    if isinstance(value, (int, float, decimal.Decimal)):
        # Strip scale without Decimal.normalize(), which can round long JSON
        # numbers to the current decimal context's precision.
        number = format(decimal.Decimal(str(value)), 'f')
        if '.' in number:
            number = number.rstrip('0').rstrip('.')
        return {'$numeric': '0' if number == '-0' else number}
    if isinstance(value, list):
        return [canonical(x) for x in value]
    if isinstance(value, dict):
        return {k: canonical(v) for k, v in value.items()}
    return value


def row_hashes(conn, schema, table, columns):
    query = sql.SQL('SELECT to_jsonb(r) FROM (SELECT {} FROM {}) r').format(
        sql.SQL(',').join(map(sql.Identifier, columns)), sql.Identifier(schema, table))
    hashes = []
    with conn.cursor(name='preservation_rows') as cursor:
        cursor.execute(query)
        for row, in cursor:
            raw = json.dumps(canonical(row), sort_keys=True, ensure_ascii=False, separators=(',', ':'))
            hashes.append(hashlib.sha256(raw.encode()).digest())
    return hashes


def manifest(conn, baseline=None):
    tables = conn.execute("""SELECT table_schema,table_name FROM information_schema.tables
        WHERE table_type='BASE TABLE' AND table_schema NOT IN ('information_schema','pg_catalog')
        ORDER BY 1,2""").fetchall()
    result = {}
    for schema, table in tables:
        key = schema + '.' + table
        if baseline is not None and key not in baseline:
            continue
        cols = baseline[key]['columns'] if baseline is not None else [x[0] for x in conn.execute(
            'SELECT column_name FROM information_schema.columns WHERE table_schema=%s AND table_name=%s ORDER BY ordinal_position',
            (schema, table)).fetchall()]
        hashes = row_hashes(conn, schema, table, cols)
        digest = hashlib.sha256(b''.join(sorted(hashes))).hexdigest()
        result[key] = dict(columns=cols, count=len(hashes), sha256=digest)
    return result


def pg_environment(config):
    env = os.environ.copy()
    env.update(PGHOST=config['host'], PGPORT=str(config['port']), PGUSER=config['user'],
               PGDATABASE=config['dbname'], PGPASSWORD=config.get('password') or '', PGCONNECT_TIMEOUT='5')
    return env


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=['backup', 'restore', 'verify-copy', 'verify-source', 'verify-workflow'])
    parser.add_argument('--artifacts', required=True)
    args = parser.parse_args()
    folder = Path(args.artifacts).resolve()
    if not folder.is_relative_to(ROOT / '.runtime'):
        raise RuntimeError('Sensitive artifacts must stay in the ignored .runtime directory')
    if args.action == 'backup':
        folder.mkdir(parents=True, exist_ok=False)
        config = source_config()
        with connect(config) as conn:
            conn.execute('SET TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY')
            identity = conn.execute("SELECT current_database(),host(inet_server_addr()),inet_server_port(),current_setting('data_directory')").fetchone()
            if identity[1] not in ('127.0.0.1', '::1'):
                raise RuntimeError('Source server is not loopback')
            snapshot = conn.execute('SELECT pg_export_snapshot()').fetchone()[0]
            env = pg_environment(config)
            env['PGOPTIONS'] = '-c default_transaction_read_only=on'
            subprocess.run([str(PG/'pg_dump.exe'), '--format=custom', '--create', '--snapshot='+snapshot,
                            '--file='+str(folder/'MIS.backup')], env=env, check=True)
            before = manifest(conn)
            migrations = [r[0] for r in conn.execute('SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1')]
        (folder/'before.json').write_text(json.dumps(before, indent=2), encoding='utf-8')
        metadata = dict(source=dict(database=identity[0], address=identity[1], port=identity[2], dataDirectory=identity[3]),
                        utc=datetime.datetime.now(datetime.timezone.utc).isoformat(), migrations=migrations,
                        backupSha256=hashlib.sha256((folder/'MIS.backup').read_bytes()).hexdigest(),
                        target=dict(host='127.0.0.1', port=55439, dbname='mis_upgrade_20261205', user='workspace_test'))
        (folder/'metadata.json').write_text(json.dumps(metadata, indent=2), encoding='utf-8')
        print(json.dumps(dict(source=metadata['source'], tables=len(before), records=sum(x['count'] for x in before.values()),
                              backupBytes=(folder/'MIS.backup').stat().st_size, sha256=metadata['backupSha256'])))
        return
    metadata = read_json(folder/'metadata.json')
    target = metadata['target']
    if target != dict(host='127.0.0.1', port=55439, dbname='mis_upgrade_20261205', user='workspace_test'):
        raise RuntimeError('Unexpected target; refusing operation')
    if args.action == 'restore':
        if hashlib.sha256((folder/'MIS.backup').read_bytes()).hexdigest() != metadata['backupSha256']:
            raise RuntimeError('Backup checksum mismatch')
        # CREATE DATABASE fails if the copy already exists; never reset an existing copy.
        with psycopg.connect(**dict(target, dbname='postgres'), autocommit=True) as conn:
            conn.execute(sql.SQL('CREATE DATABASE {}').format(sql.Identifier(target['dbname'])))
        with (folder/'restore.log').open('w', encoding='utf-8') as log:
            subprocess.run([str(PG/'pg_restore.exe'), '--exit-on-error', '--no-owner', '--no-privileges',
                            '--dbname='+target['dbname'], str(folder/'MIS.backup')], env=pg_environment(target),
                           stdout=log, stderr=log, check=True)
        print('Backup restored to the separate local cluster; original ownership and ACL remain in the backup.')
        return
    before = read_json(folder/'before.json')
    if args.action == 'verify-workflow':
        differences = []
        with connect(target) as reference, connect(dict(target, dbname='mis_upgrade_workflow_20261205')) as workflow:
            for key, table in before.items():
                if key == 'public.__EFMigrationsHistory':
                    continue
                schema, name = key.split('.', 1)
                original = Counter(row_hashes(reference, schema, name, table['columns']))
                tested = Counter(row_hashes(workflow, schema, name, table['columns']))
                if original - tested:
                    differences.append(key)
        result = dict(checkedTables=len(before)-1, missingOrModifiedOriginalRows=differences,
                      note='Additional synthetic workflow rows are allowed; every original row must remain identical')
        (folder/'verify-workflow.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
        print(json.dumps(result))
        if differences:
            raise RuntimeError('Workflow modified original rows')
        return
    with connect(source_config() if args.action == 'verify-source' else target) as conn:
        after = manifest(conn, before)
    differences = [k for k in before if before[k] != after.get(k)]
    # Only EF history gains rows as part of the copy upgrade.
    unexpected = [k for k in differences if args.action == 'verify-source' or k != 'public.__EFMigrationsHistory']
    result = dict(checkedTables=len(before), checkedOriginalRecords=sum(x['count'] for x in before.values()),
                  differences=differences, unexpected=unexpected)
    (folder/(args.action+'.json')).write_text(json.dumps(result, indent=2), encoding='utf-8')
    print(json.dumps(result))
    if unexpected:
        raise RuntimeError('Preservation check failed')


if __name__ == '__main__':
    main()
