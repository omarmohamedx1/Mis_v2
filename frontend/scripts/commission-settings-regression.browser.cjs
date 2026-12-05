// Run against a disposable local API database only. All real API calls are read-only.
const { chromium } = require(process.env.MIS_PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const crypto = require('node:crypto');
const base = process.env.MIS_UI_TEST_URL || 'http://127.0.0.1:5188';
const api = process.env.MIS_API_TEST_URL || 'http://127.0.0.1:5189/api';
for (const url of [base, api]) assert(['127.0.0.1', 'localhost'].includes(new URL(url).hostname), 'Local hosts only');
// Synthetic credentials exist ONLY in the explicitly created isolated UI test database.
const id = process.env.MIS_TEST_USER_ID || 'aaaaaaaa-0000-0000-0000-000000000001';
const encode = x => Buffer.from(JSON.stringify(x)).toString('base64url');
const unsigned = encode({ alg: 'HS256', typ: 'JWT' }) + '.' + encode({ sub: id, role: 'Admin', permission: '*', access_version: '1', iss: 'MIS', aud: 'MIS.Frontend', exp: Math.floor(Date.now() / 1000) + 3600 });
const token = process.env.MIS_TEST_ACCESS_TOKEN || unsigned + '.' + crypto.createHmac('sha256', 'isolated-ui-only-signing-key-not-for-real-use-20261202').update(unsigned).digest('base64url');
const passed = [], responses = [], errors = [];
(async () => {
 const browser = await chromium.launch({ executablePath: process.env.MIS_TEST_CHROME, headless: true });
 try {
  const get = async path => {
   const r = await fetch(api + '/accounting/commissions' + path, { headers: { Authorization: 'Bearer ' + token } });
   assert.equal(r.status, 200, path + ': ' + await r.clone().text()); return r.json();
  };
  const rules = await get('/rules');
  assert.equal(rules.filter(x => x.kind === 'DISTRIBUTION').length, 30);
  assert.equal(rules.filter(x => x.kind === 'BANK').length, 7);
  assert.equal(rules.find(x => x.kind === 'TAX').tax, 2);
  const seed = JSON.parse(fs.readFileSync('backend/MIS.Infrastructure/Persistence/Seeds/commission-workbook.json', 'utf8'));
  for (const values of seed.distribution) {
   const r = rules.find(x => x.kind === 'DISTRIBUTION' && x.company === values[0]);
   assert.deepEqual([r.company, r.collector, r.supervisor, r.owner, r.manager], values);
  }
  for (const expected of seed.banks) {
   const r = rules.find(x => x.kind === 'BANK' && x.bucket.toUpperCase() === expected.bucket.toUpperCase());
   assert(r, expected.bucket);
   assert.deepEqual([r.company, r.flatTarget], [expected.company, expected.flatTarget]);
  }
  const inherited = await get('/rules/distributions');
  assert.equal(inherited.filter(x => x.status === 'INHERITED').length, 6);
  assert.equal(inherited.filter(x => x.status === 'UNCONFIGURED').length, 1);
  passed.push('Real HTTP 200: 30 exact distributions, 7 banks, tax 2%, six inherited / W.Off unconfigured');
  for (const language of ['en', 'ar']) for (const category of ['COLLECTOR', 'SUPERVISOR', 'OWNER', 'MANAGER']) {
   const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
   await context.addInitScript(({ token, id, language }) => {
    localStorage.setItem('mis.auth', JSON.stringify({ accessToken: token, user: { id, username: 'isolated-ui', fullName: 'UI tester', roles: ['Admin'], permissions: ['*'], department: 'ACCOUNTING' } }));
    localStorage.setItem('mis.language', language);
   }, { token, id, language });
   await context.route('**/*', route => {
    const req = route.request(), url = new URL(req.url());
    if (![new URL(base).origin, new URL(api).origin].includes(url.origin)) return route.abort();
    assert(['GET', 'OPTIONS'].includes(req.method()), 'No real API writes permitted');
    return route.continue();
   });
   const page = await context.newPage(); page.setDefaultTimeout(15000);
   page.on('pageerror', e => errors.push(e.message));
   page.on('response', r => { if (r.url().includes('/accounting/commissions')) responses.push({ url: r.url(), status: r.status() }); });
   await page.goto(base + '/finance/commissions?category=' + category);
   for (let refresh = 0; refresh < 2; refresh++) {
    if (refresh) await page.reload();
    await page.getByRole('button', { name: language === 'en' ? 'Commission Settings & Rules' : 'إعدادات وقواعد العمولات', exact: true }).click();
    const modal = page.locator('.commission-settings-modal');
    await page.waitForFunction(() => document.querySelectorAll('.commission-settings-modal tbody tr').length === 30);
    assert.equal(await modal.getByRole('alert').count(), 0);
    for (let tab = 0; tab < 5; tab++) {
     await modal.locator('nav button').nth(tab).click();
     if (tab === 0) assert.equal(await modal.locator('tbody tr').count(), 30);
     if (tab === 1) assert.equal(await modal.locator('tbody tr').count(), 7);
     if (tab === 2) assert.match(await modal.innerText(), /2%/);
     assert.equal(await modal.getByRole('alert').count(), 0);
    }
   }
   passed.push(`${language} ${category}: all five tabs, refresh, real API`);
   // Inject only the failing response; successful settings still come from PostgreSQL.
   if (category === 'COLLECTOR') {
    for (const failure of ['rules/distributions', 'advances', 'rules']) {
     await context.route('**/accounting/commissions/' + failure, route => route.fulfill({ status: failure === 'rules/distributions' ? 404 : 500, json: { message: 'Regression test failure' } }));
     await page.reload();
     await page.getByRole('button', { name: language === 'en' ? 'Commission Settings & Rules' : 'إعدادات وقواعد العمولات', exact: true }).click();
     const modal = page.locator('.commission-settings-modal');
     if (failure === 'rules') { await modal.getByRole('alert').waitFor(); assert.equal(await modal.locator('tbody').count(), 0); }
     else {
      await page.waitForFunction(() => document.querySelectorAll('.commission-settings-modal tbody tr').length === 30);
      await modal.locator('nav button').nth(failure === 'advances' ? 4 : 1).click();
      await modal.getByRole('alert').waitFor();
      if (failure === 'rules/distributions') assert.equal(await modal.locator('tbody tr').count(), 7);
      else assert.equal(await modal.locator('tbody').count(), 0);
     }
     await context.unroute('**/accounting/commissions/' + failure);
     await modal.getByRole('button', { name: language === 'en' ? 'Retry' : 'إعادة المحاولة', exact: true }).click();
     await modal.getByRole('alert').waitFor({ state: 'detached' });
     passed.push(`${language}: ${failure} failure isolated, retry recovers`);
    }
   }
   await context.close();
  }
  assert.deepEqual(errors, []);
  console.log(JSON.stringify({ passed, errors, realResponses: responses.filter(x => x.status === 200).length }, null, 2));
 } finally { await browser.close(); }
})().catch(e => { console.error(e); process.exitCode = 1; });
