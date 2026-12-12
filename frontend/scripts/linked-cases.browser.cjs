const { chromium } = require(process.env.MIS_PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const base = process.env.MIS_UI_TEST_URL || 'http://127.0.0.1:5198';
assert(['localhost', '127.0.0.1'].includes(new URL(base).hostname));

async function run() {
  const browser = await chromium.launch({ executablePath: process.env.MIS_TEST_CHROME });
  try {
    const context = await browser.newContext({ serviceWorkers: 'block' });
    const id = '00000000-0000-4000-8000-000000000055';
    const legal = '/legal/cases/' + id;
    const collection = '/collections/cases/' + id;
    const item = {
      id, collectionCaseId: id, caseNumber: 'CASE-QA', status: 'LEGAL', collectionStatus: 'LEGAL',
      legalStage: 'INTAKE', customerName: 'QA client', originalAmount: 300, outstandingBalance: 300,
      overdueBalance: 0, daysPastDue: 0, receivedAt: '2026-01-01', updatedAt: '2026-01-01',
      timeline: [], payments: [], promises: [], actions: [], canManage: true,
    };
    const writes = [], errors = [];
    await context.addInitScript(() => {
      localStorage.setItem('mis.language', 'en');
      const readOnly = sessionStorage.getItem('readOnly');
      const user = { id: 'qa', fullName: 'QA', username: 'qa', department: 'LEGAL',
        roles: readOnly ? [] : ['Admin'], permissions: readOnly ? ['legal.access'] : ['*'] };
      localStorage.setItem('mis.auth', JSON.stringify({ accessToken: 'test', user }));
    });
    await context.route('**/*', route => {
      const req = route.request(), url = new URL(req.url());
      if (url.origin !== base) return route.abort();
      if (!url.pathname.startsWith('/api/')) return route.continue();
      const path = url.pathname.slice(4);
      const ok = json => route.fulfill({ json });
      if (req.method() !== 'GET') {
        writes.push([req.method(), path]);
        if (path === legal + '/file') Object.assign(item, req.postDataJSON());
        else if (path === legal + '/actions') item.actions.push({ ...req.postDataJSON(), id: 'act', createdAt: '2026-01-02' });
        else return route.abort();
        item.updatedAt = '2026-01-0' + (writes.length + 1);
        return ok(item);
      }
      if (path === collection || path === legal) return ok(item);
      if (path === '/legal/dashboard') return ok({ canManage: item.canManage });
      if (path === '/legal/cases') return ok({ items: [item], totalPages: 1, totalCount: 1, pageSize: 20, page: 1 });
      return ok([]);
    });
    const page = await context.newPage();
    page.setDefaultTimeout(6500);
    page.on('pageerror', e => { errors.push(e.message); console.log(e.message); });
    const button = name => page.getByRole('button', { name, exact: true });
    await page.goto(base + collection);
    await button('Open legal file').click();
    await page.waitForURL(base + legal);
    const court = page.locator('input[name=courtName]');
    await court.fill('QA court');
    await button('Save file').click();
    await page.getByText('Legal file saved.').waitFor();
    assert.equal(item.courtName, 'QA court');
    await court.fill('Unsaved draft');
    await page.locator('textarea[name=notes]').last().fill('Test note');
    await button('Save action').click();
    await page.getByText('Action recorded.').waitFor();
    assert.equal(item.actions[0].notes, 'Test note');
    assert.equal(await court.inputValue(), 'Unsaved draft');
    await button('Collections case').click();
    await page.waitForURL(base + collection);
    await button('Open legal file').click();
    await court.waitFor();
    assert.equal(await court.inputValue(), 'QA court');
    await page.getByRole('link', { name: 'Back to cases' }).click();
    await page.getByText('CASE-QA', { exact: true }).click();
    await page.waitForURL(base + legal);
    item.canManage = false;
    await page.evaluate(() => sessionStorage.setItem('readOnly', '1'));
    await page.reload();
    await court.waitFor();
    assert(await court.isDisabled());
    for (const name of ['Save file', 'Save action', 'Collections case']) assert.equal(await button(name).count(), 0);
    assert.deepEqual(writes, [['PUT', legal + '/file'], ['POST', legal + '/actions']]);
    assert.deepEqual(errors, []);
    console.log('PASS collections, legal case, save, action, draft preservation, return, list, read-only');
  } finally { await browser.close(); }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
