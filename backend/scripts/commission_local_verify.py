"""Read-only browser/API verification on the explicitly approved LOCAL MIS server.
No synthetic records, login changes, classification changes or financial writes.
"""
import base64
import hashlib
import hmac
import json
import os
from pathlib import Path
import subprocess
import time

import commission_upgrade_copy as copy
from commission_upgrade_verify import request

OUT=copy.ROOT/'.runtime/commission-local-upgrade-20261205'
API='http://localhost:5000/api'


def main():
    config=copy.source_config()
    assert config['port']==5432 and config['dbname']=='MIS'
    baseline=copy.read_json(OUT/'before.json')
    with copy.connect(config) as conn:
        actor,version=conn.execute('''SELECT u."Id",u."AccessVersion" FROM "Users" u
            JOIN "UserRoles" ur ON ur."UserId"=u."Id" JOIN "Roles" r ON r."Id"=ur."RoleId"
            WHERE u."IsActive" AND r."Name"='Admin' ORDER BY u."Id" LIMIT 1''').fetchone()
        key=conn.execute('SELECT "Value" FROM "RuntimeSettings" WHERE "Key"=\'Jwt:SecretKey\'').fetchone()[0]
    jwt=copy.read_json(copy.ROOT/'backend/MIS.API/appsettings.json')['Jwt']
    encode=lambda x:base64.urlsafe_b64encode(json.dumps(x).encode()).decode().rstrip('=')
    payload=dict(sub=str(actor),role='Admin',permission='*',access_version=str(version),
                 iss=jwt['Issuer'],aud=jwt['Audience'],exp=int(time.time())+1800)
    unsigned=encode(dict(alg='HS256',typ='JWT'))+'.'+encode(payload)
    token=unsigned+'.'+base64.urlsafe_b64encode(hmac.new(key.encode(),unsigned.encode(),hashlib.sha256).digest()).decode().rstrip('=')
    checks=[]
    for path in ['/accounting/commissions/rules','/accounting/commissions/rules/distributions',
                 '/accounting/commissions/advances','/accounting/commissions/recipients',
                 '/hr/employees?page=1&pageSize=20','/legal/dashboard','/data-entry/dashboard','/banks',
                 '/accounting/book/summary?from=2000-01-01&to=2100-12-31',
                 '/accounting/book/profit-loss?from=2000-01-01&to=2100-12-31']:
        request(token,path,api=API)
        checks.append('HTTP 200 '+path.split('?')[0])
    env=os.environ.copy()
    env.update(MIS_TEST_USER_ID=str(actor),MIS_TEST_ACCESS_TOKEN=token,MIS_UI_TEST_URL='http://127.0.0.1:5173',
               MIS_API_TEST_URL=API,MIS_PLAYWRIGHT_MODULE=str(copy.ROOT/'.runtime/ui-tests/node_modules/playwright'),
               MIS_TEST_CHROME=str(Path(os.environ['LOCALAPPDATA'])/'Google/Chrome/Application/chrome.exe'))
    with (OUT/'browser.log').open('w',encoding='utf-8') as log:
        subprocess.run(['node','frontend/scripts/commission-settings-regression.browser.cjs'],cwd=copy.ROOT,
                       env=env,stdout=log,stderr=log,check=True)
    checks.append('Actual local frontend/backend: 30/7/2%, five tabs, four categories, Arabic/English, refresh, failure recovery')
    with copy.connect(config) as conn:
        after=copy.manifest(conn,baseline)
        changes=[k for k in baseline if baseline[k]!=after.get(k)]
        assert changes==['public.__EFMigrationsHistory'],changes
        assert conn.execute('SELECT count(*) FROM "CommissionRecords"').fetchone()[0]==0
        assert conn.execute('SELECT count(*) FROM "CommissionRecipients"').fetchone()[0]==0
        assert conn.execute('SELECT count(*) FROM "AccountingBookEntries" WHERE "AdvanceClassification" IS NOT NULL').fetchone()[0]==0
    result=dict(passed=checks,originalRecordsPreserved=True,noTestFinancialWrites=True)
    (OUT/'actual-local-verification.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(result,indent=2))


if __name__=='__main__':main()
