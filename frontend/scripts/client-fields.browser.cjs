const { chromium } = require(process.env.MIS_PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const base = process.env.MIS_UI_TEST_URL || 'http://127.0.0.1:5198';
assert(['localhost', '127.0.0.1'].includes(new URL(base).hostname));

async function run() {
  const browser = await chromium.launch({ executablePath: process.env.MIS_TEST_CHROME });
  try {
    const page = await browser.newPage({ serviceWorkers: 'block' });
    page.setDefaultTimeout(6000);
    const client = { id: 'client1', customerName: 'Test client', data: 'Source',
      fields: { Data: 'Source', Notes: 'Separate notes', 'Extra column': 'Original' } };
    const writes = [], errors = [];
    let unavailable = true;
    const details = { customerNameEnglish: 'Test client', caseNumber: 'QA1', caseId: 'case1' };
    page.on('pageerror', e => errors.push(e.message));
    await page.addInitScript(() => {
      localStorage.setItem('mis.language', 'en');
      const user = { id: 'qa', username: 'qa', fullName: 'QA', department: 'DATA_ENTRY', roles: ['Admin'], permissions: ['*'] };
      localStorage.setItem('mis.auth', JSON.stringify({ accessToken: 'test', user }));
    });
    await page.route('**/*', route => {
      const req = route.request(), url = new URL(req.url());
      if (url.origin !== base) return route.abort();
      if (!url.pathname.startsWith('/api/')) return route.continue();
      if (req.method() !== 'GET') {
        writes.push([req.method(), url.pathname]);
        if (url.pathname !== '/api/data-entry/clients/client1' || req.method() !== 'PUT') return route.abort();
        const body = req.postDataJSON();
        client.data = body.data;
        client.fields = { Data: body.data, ...body.fields };
        return route.fulfill({ json: client });
      }
      if (url.pathname.endsWith('/documents')) return unavailable
        ? route.fulfill({ status: 503, json: { message: 'Offline' } })
        : route.fulfill({ json: [] });
      if (url.pathname.endsWith('/client1')) return route.fulfill({ json: { ...client, ...details } });
      return route.fulfill({ json: { items: [client], totalCount: 1, page: 1, pageSize: 200, totalPages: 1 } });
    });
    const btn = name => page.getByRole('button', { name, exact: true });
    const field = name => page.getByRole('dialog').getByLabel(name, { exact: true });
    async function openEdit() {
      await btn('Actions').click();
      await page.getByText('Edit', { exact: true }).click();
      await field('Data').waitFor();
    }
    await page.goto(base + '/data-entry/clients');
    await openEdit();
    await field('Data').fill('Changed');
    await field('New detail').fill(' EXTRA COLUMN ');
    await field('Value').fill('001245');
    await btn('Save').click();
    await page.getByText(/column already exists/).waitFor();
    assert.equal(writes.length, 0);
    assert.equal(await field('Extra column').inputValue(), 'Original');
    await field('New detail').fill('New code');
    await btn('Save').click();
    await page.getByText('001245', { exact: true }).waitFor();
    assert.deepEqual(writes, [['PUT', '/api/data-entry/clients/client1']]);
    await openEdit();
    for (const [name, expected] of Object.entries({ 'New code': '001245', Data: 'Changed', Notes: 'Separate notes', 'Extra column': 'Original' })) {
      assert.equal(await field(name).inputValue(), expected);
    }
    await btn('Cancel').click();
    await page.getByText('Test client', { exact: true }).click();
    await page.getByText('Could not load client documents').waitFor();
    for (const value of ['Changed', 'Separate notes', '001245']) await page.getByText(value, { exact: true }).waitFor();
    assert.equal(await btn('Delete client').count(), 0);
    const link = page.getByRole('link', { name: 'Open collection case' });
    assert.equal(await link.getAttribute('href'), '/collections/cases/case1');
    unavailable = false;
    await page.getByRole('button', { name: /retry|try again/i }).click();
    await page.getByText('Could not load client documents').waitFor({ state: 'hidden' });
    await page.getByText(/Upload a birth certificate/).waitFor();
    delete details.caseNumber;
    delete details.caseId;
    for (const batchStatus of ['ACCEPTED', 'DISTRIBUTED', 'DRAFT']) {
      details.batchStatus = batchStatus;
      await page.reload();
      await page.getByText('Changed', { exact: true }).waitFor();
      assert.equal(await btn('Delete client').count(), batchStatus === 'DRAFT' ? 1 : 0);
      assert.equal(await link.count(), 0);
    }
    assert.deepEqual(errors, []);
    console.log('PASS duplicate protection, direct save, leading zeros, separate Data and Notes, reopen');
  } finally { await browser.close(); }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
