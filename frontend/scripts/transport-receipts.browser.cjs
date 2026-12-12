const { chromium } = require(process.env.MIS_PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const base = process.env.MIS_UI_TEST_URL || 'http://127.0.0.1:5198';
assert(['localhost', '127.0.0.1'].includes(new URL(base).hostname));

async function run() {
  const browser = await chromium.launch({ executablePath: process.env.MIS_TEST_CHROME });
  try {
    const page = await browser.newPage({ serviceWorkers: 'block' });
    page.setDefaultTimeout(7000);
    const claim = { id: 'claim1', employeeName: 'Employee QA', purpose: 'Test trip', amount: 50,
      claimDate: '2026-01-01', attachmentFileName: 'receipt.pdf', status: 'PAID' };
    const writes = [], errors = [];
    page.on('pageerror', e => errors.push(e.message));
    await page.addInitScript(() => {
      localStorage.setItem('mis.language', 'en');
      const reader = sessionStorage.getItem('reader');
      const user = { id: 'qa', username: 'qa', fullName: 'QA', department: 'ACCOUNTING',
        roles: [], permissions: reader ? ['finance.access'] : ['accounting.access'] };
      localStorage.setItem('mis.auth', JSON.stringify({ accessToken: 'test', user }));
    });
    const api = '/api/accounting/transportation';
    await page.route('**/*', route => {
      const req = route.request(), url = new URL(req.url());
      if (url.origin !== base) return route.abort();
      if (!url.pathname.startsWith('/api/')) return route.continue();
      if (req.method() !== 'GET') {
        writes.push([req.method(), url.pathname]);
        if (url.pathname !== api + '/claim1/attachment') return route.abort();
        if (req.method() === 'DELETE') claim.attachmentFileName = null;
        if (req.method() === 'POST') claim.attachmentFileName = 'new.pdf';
        return route.fulfill({ json: claim });
      }
      return route.fulfill({ json: url.pathname === api
        ? { items: [claim], totalCount: 1, page: 1, pageSize: 200, totalPages: 1 } : [] });
    });
    const remove = page.getByRole('button', { name: 'Remove receipt', exact: true });
    await page.goto(base + '/finance/transportation');
    await remove.click();
    await page.getByRole('button', { name: 'Cancel' }).click();
    assert.equal(writes.length, 0);
    await remove.click();
    await page.locator('[role=dialog],[role=alertdialog]').getByRole('button', { name: 'Remove receipt' }).click();
    await page.getByText('receipt.pdf').waitFor({ state: 'hidden' });
    await page.getByText('Test trip').waitFor();
    await page.locator('input[type=file]').setInputFiles({ name: 'new.pdf', mimeType: 'application/pdf', buffer: Buffer.from('QA') });
    await page.getByText('new.pdf').waitFor();
    assert.deepEqual(writes, ['DELETE', 'POST'].map(method => [method, api + '/claim1/attachment']));
    claim.status = 'REJECTED';
    await page.reload();
    await page.getByText('new.pdf').waitFor();
    assert.equal(await remove.count(), 0);
    claim.status = 'PAID';
    await page.evaluate(() => sessionStorage.setItem('reader', '1'));
    await page.reload();
    await page.getByText('new.pdf').waitFor();
    assert.equal(await remove.count(), 0);
    assert.equal(await page.locator('input[type=file]').count(), 0);
    assert.deepEqual(errors, []);
    console.log('PASS cancel, receipt deletion only, re-upload, rejected claim, read-only');
  } finally { await browser.close(); }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
