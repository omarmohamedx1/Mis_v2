"""Synthetic financial workflow tests ONLY in the second disposable upgraded copy.

Never run against MIS or the read-only reference copy. Existing records are not edited.
"""
import datetime
import io
import json
import urllib.request
import uuid
import openpyxl

import commission_upgrade_copy as copy
from commission_upgrade_verify import credentials, request, OUT

TARGET = dict(host='127.0.0.1', port=55439, dbname='mis_upgrade_workflow_20261205', user='workspace_test')
API = 'http://127.0.0.1:5190/api'


def main():
    with copy.connect(TARGET) as conn:
        assert conn.execute('SELECT count(*) FROM "CommissionRecords"').fetchone()[0] == 0, 'Use a fresh disposable workflow copy'
    actor, token = credentials(TARGET)
    call = lambda path, data=None, method=None: request(token, path, data, method, API)
    root = '/accounting/commissions'
    checks = []
    lookups = call(root+'/lookups')
    employee, bank = lookups['employees'][0], lookups['banks'][0]
    today = datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=2))).date()
    date = today.isoformat()
    period = f'?from={date}&to={date}'
    accounts = call('/finance/accounts')
    def account(code):
        return next(x['id'] for x in accounts if x['code'] == code)
    advance = call('/accounting/book/entries', dict(category='ADVANCE',transactionDate=date,amount=500,
        accountId=account('113100'),counterAccountId=account('110300'),description='ISOLATED UPGRADE TEST ADVANCE',
        employeeId=employee['id'],requestId=str(uuid.uuid4())))
    current = lambda: next(x for x in call(root+'/advances') if x['id'] == advance['id'])
    assert current()['classification'] is None
    call(root+'/advances/'+advance['id']+'/classification', dict(classification='COMMISSION'), 'PUT')
    assert current()['classification'] == 'COMMISSION'
    before = call('/accounting/book/summary'+period)
    pnl_before = call('/accounting/book/profit-loss'+period)
    input = dict(requestId=str(uuid.uuid4()),employeeId=employee['id'],bankId=bank['id'],category='COLLECTOR',
        date=date,year=today.year,month=today.month,lines=[dict(bucket='BKT 1',collectionAmount=100000)],
        bonus=100,deduction=50,advances=[dict(advanceId=advance['id'],amount=200)])
    preview = call(root+'/preview', input)
    assert preview['net'] == 1810 and preview['tax'] == 40
    input['previewHash'] = preview['hash']
    row = call(root, input)
    assert row['status'] == 'DRAFT' and current()['remaining'] == 500
    def transition(row, operation, **extra):
        return call(root+'/'+row['id']+'/action',dict(operation=operation,revision=row['revision'],confirmed=True,**extra))
    row = transition(row,'approve')
    assert current()['reserved'] == 200 and current()['remaining'] == 500
    row = transition(row,'pay')
    repeat = transition(row,'pay')
    assert row['journalId'] == repeat['journalId'] and row['status'] == 'PAID'
    journal = call('/finance/journals/'+row['journalId'])
    lines = journal['lines']
    assert sum(x['debit'] for x in lines) == sum(x['credit'] for x in lines) == 2010
    assert next(x for x in lines if x['accountId']==account('110300'))['credit'] == 1810
    assert next(x for x in lines if x['accountId']==account('113100'))['credit'] == 200
    after = call('/accounting/book/summary'+period)
    pnl_after = call('/accounting/book/profit-loss'+period)
    assert after['expenses']-before['expenses'] == 2010
    assert after['cashOut']-before['cashOut'] == 1810
    assert before['companyIncome']-after['companyIncome'] == 2010
    assert pnl_after['totalExpenses']-pnl_before['totalExpenses'] == 2010
    assert current()['remaining'] == 300
    checks.append('Approval/payment: expense 2010, cash 1810, advance settlement 200; repeat pay returns same journal; reports deduct once')
    original = next(r for r in call(root+'/rules') if r['kind']=='DISTRIBUTION' and r['company']==12)
    changed = call(root+'/rules',dict(original,collector=3,**{'from':date}))
    assert changed['version'] == original['version']+1 and changed['familyId'] == original['familyId']
    assert call(root+'/'+row['id'])['calculation'] == row['calculation']
    new_preview = call(root+'/preview',dict(input,advances=[],bonus=0,deduction=0))
    assert new_preview['net'] == 2940
    assert call(root+'/history/'+original['familyId'])
    checks.append('Rate edit creates version 2 and audit; paid commission snapshot remains unchanged while new previews use new rate')
    row = transition(row,'reverse',reason='Isolated upgrade verification reversal')
    assert row['status'] == 'CANCELLED' and current()['remaining'] == 500
    assert call('/accounting/book/profit-loss'+period)['totalExpenses'] == pnl_before['totalExpenses']
    checks.append('Reversal restores advance balance and removes commission expense exactly once')
    recipient = dict(id=str(uuid.uuid4()),bankId=bank['id'],collectorUserId=actor,employeeId=employee['id'],
                     category='OWNER',active=True,**{'from':date,'to':None})
    call(root+'/recipients',recipient)
    assert any(r['id']==recipient['id'] for r in call(root+'/recipients'))
    call(root+'/automatic/preview',dict(year=today.year,month=today.month,category='OWNER'))
    checks.append('Explicit beneficiary assignment saves, loads, and supports automatic preview')
    # Synthetic workbook uses original 16-column layout; never imports the user's examples.
    headers=['Date','Name','Job Title','Bank','Month','Comm Company','Bucket','Flat - Target','Collection Amount',
             'Commission Rate','Commission Amount','Bonus','Commission Advances','Deduction','Tax','Net Commission']
    wb=openpyxl.Workbook(); sheet=wb.active; sheet.title='Commissions'; sheet.append(headers)
    sheet.append([today,employee['code'],None,bank['name'],today.month,12,'BKT 1',10,100000,.5,500,100,0,0,10,590])
    stream=io.BytesIO(); wb.save(stream)
    boundary='mis-upgrade-'+uuid.uuid4().hex
    body=(f'--{boundary}\r\nContent-Disposition: form-data; name="category"\r\n\r\nOWNER\r\n'
          f'--{boundary}\r\nContent-Disposition: form-data; name="year"\r\n\r\n{today.year}\r\n'
          f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="isolated.xlsx"\r\n'
          'Content-Type: application/vnd.openxmlformats-officedocument.spreadsheetml.sheet\r\n\r\n').encode()+stream.getvalue()+f'\r\n--{boundary}--\r\n'.encode()
    req=urllib.request.Request(API+root+'/import/preview',data=body,headers={'Authorization':'Bearer '+token,
        'Content-Type':'multipart/form-data; boundary='+boundary,'Accept-Language':'en'})
    with urllib.request.urlopen(req,timeout=60) as response: imported=json.load(response)
    assert len(imported['rows'])==1 and imported['rows'][0]['errors']==[], imported['rows'][0]['errors']
    assert imported['rows'][0]['preview']['net']==590
    draft=call(root+'/batch',dict(inputs=[imported['rows'][0]['input']],importKeys=[imported['fileHash']]))[0]
    assert draft['status']=='DRAFT' and draft['calculation']['net']==590
    exported=call(root+'/export/records'+period+'&category=OWNER')
    sheet=openpyxl.load_workbook(io.BytesIO(exported),data_only=True).worksheets[0]
    assert sheet.cell(2,16).value == 590
    checks.append('Original-layout Excel import preview/confirmation creates draft; actual export retains net 590')
    (OUT/'workflow-verification.json').write_text(json.dumps(dict(passed=checks),indent=2),encoding='utf-8')
    print(json.dumps(dict(passed=checks),indent=2))


if __name__=='__main__': main()
