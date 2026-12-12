// Actual Chrome layout checks. Every API request is intercepted; no real data is written.
const { chromium } = require(process.env.MIS_PLAYWRIGHT_MODULE || 'playwright');
const fs = require('node:fs');
const assert = require('node:assert/strict');
const base = process.env.MIS_UI_TEST_URL || 'http://127.0.0.1:5198';
assert(['127.0.0.1', 'localhost'].includes(new URL(base).hostname));
const out = '.runtime/ui-tests/commission-settings'; fs.mkdirSync(out, { recursive: true });
const seed = JSON.parse(fs.readFileSync('backend/MIS.Infrastructure/Persistence/Seeds/commission-workbook.json', 'utf8'));
const defaults = { version: 1, from: '2000-01-01', to: null, active: true, bankId: null, bucket: '', company: 0, collector: 0, supervisor: 0, owner: 0, manager: 0, tax: 2, flatTarget: null };
const rules = seed.distribution.map((r, i) => ({ ...defaults, id: `distribution-${i}`, familyId: `distribution-${i}`, kind: 'DISTRIBUTION', company: r[0], collector: r[1], supervisor: r[2], owner: r[3], manager: r[4] }));
rules.push(...seed.banks.map((r, i) => ({ ...defaults, id: `bank-${i}`, familyId: `bank-${i}`, kind: 'BANK', bucket: r.bucket, company: r.company, flatTarget: r.flatTarget })));
rules.push({ ...defaults, id: 'bank-real-zero', kind: 'BANK', bankId: 'bank', bucket: 'BKT ZERO', company: 1 });
rules.push({ ...defaults, id: 'tax', familyId: 'tax', kind: 'TAX', tax: 2.03125 });
const distributions = rules.filter(r => r.kind === 'BANK').map(r => {
  const source = rules.find(x => x.kind === 'DISTRIBUTION' && x.company === r.company);
  return { bankRuleId: r.id, asOf: '2026-12-01', status: source ? 'INHERITED' : 'UNCONFIGURED', distributionRuleId: source?.id ?? null, distributionBankId: null, version: source?.version ?? null, collector: source?.collector ?? null, supervisor: source?.supervisor ?? null, owner: source?.owner ?? null, manager: source?.manager ?? null };
});
Object.assign(distributions.at(-1), { collector: 0, supervisor: .03125, distributionBankId: 'bank' });
const lookups = { employees: [{ id: 'emp', name: 'Employee with a complete descriptive name', code: 'E001', jobTitle: 'Collector' }], banks: [{ id: 'bank', name: 'National Test Bank — Corporate Collection Division', nameArabic: 'بنك الاختبار الوطني — إدارة تحصيل الشركات' }], collectors: [{ id: 'collector', name: 'Collector with a complete descriptive name' }], expenseAccounts: [], canManage: true, canApprove: true, canReverse: true };
const recipients = Array.from({ length: 25 }, (_, i) => ({ id: `recipient-${i}`, bankId: 'bank', collectorUserId: 'collector', employeeId: 'emp', category: ['COLLECTOR', 'SUPERVISOR', 'OWNER', 'MANAGER'][i % 4], from: '2020-01-01', to: '2030-12-31', active: i % 2 === 0 }));
const advances = Array.from({ length: 30 }, (_, i) => ({ id: `advance-${i}`, employee: 'Employee with a complete descriptive name', code: 'E001', document: `ADV-2026-${String(i).padStart(4, '0')}`, remaining: 123456.78, reserved: i % 2 ? 50 : 0, classification: i % 3 ? 'COMMISSION' : null }));
const history = [{ createdAt: '2026-12-01T08:00:00Z', actorName: 'Authorized accountant', reason: 'Explicitly approved percentage revision', beforeJson: JSON.stringify({ company: 12, collector: 2, supervisor: 1, owner: .5, manager: .03125, from: '2020-01-01', to: null, active: true, version: 1 }), afterJson: JSON.stringify({ company: 12, collector: 2, supervisor: 1, owner: .5, manager: .0625, from: '2027-01-01', to: null, active: true, version: 2 }) }];
const words = {
 en: { settings: 'Commission Settings & Rules', tabs: ['Commission percentages', 'Bank Commission Rules', 'Tax settings', 'Automatic calculation recipients', 'Classify outstanding advances'], open: 'Open', history: 'Change history', close: 'Close', save: 'Save', owner: 'Comm Owner', zero: 'BKT ZERO', missing: 'Not configured', confirm: 'Confirm', commission: 'Commission Advance' },
 ar: { settings: 'إعدادات وقواعد العمولات', tabs: ['جدول نسب العمولات', 'قواعد عمولات البنوك', 'إعداد الضريبة', 'مستفيدو الحساب التلقائي', 'تصنيف السلف القائمة'], open: 'فتح', history: 'سجل التغييرات', close: 'إغلاق', save: 'حفظ', owner: 'عمولات الـ Owner', zero: 'BKT ZERO', missing: 'غير مهيأة', confirm: 'تأكيد', commission: 'سلفة عمولة' },
};
const sizes = [[1366, 768], [1440, 900], [1920, 1080], [820, 1180], [390, 844]];
const errors = [], passed = [], writes = [];
(async () => {
 const browser = await chromium.launch({ executablePath: process.env.MIS_TEST_CHROME, headless: true });
 try {
  for (const language of ['en', 'ar']) for (const [width, height] of sizes) {
   const context = await browser.newContext({ viewport: { width, height } }); const w = words[language];
   await context.addInitScript(lang => { localStorage.setItem('mis.auth', JSON.stringify({ accessToken: 'test', user: { id: 'ui-test', fullName: 'UI Test', username: 'tester', roles: ['Admin'], permissions: ['*'], department: 'ACCOUNTING' } })); localStorage.setItem('mis.language', lang); }, language);
   await context.route('**/*', async route => {
    const req = route.request(), url = new URL(req.url()); if (!url.pathname.startsWith('/api/')) return url.origin === base ? route.continue() : route.abort();
    let body; try { body = req.postDataJSON(); } catch { body = null; }
    if (req.method() !== 'GET') writes.push({ path: url.pathname, body });
    const path = url.pathname.replace('/api/accounting/commissions', '');
    const data = path === '/lookups' ? lookups : path === '/rules' ? body || rules : path === '/rules/distributions' ? distributions : path === '/recipients' ? body || recipients : path === '/advances' ? advances : path.startsWith('/history/') ? history : path.includes('/classification') ? {} : { items: [], totalCount: 0, totals: { net: 0, collectionAmount: 0, gross: 0, bonus: 0, advances: 0, deduction: 0, tax: 0 }, approved: 0, paid: 0, unpaid: 0, categories: [] };
    return route.fulfill({ json: data });
   });
   const page = await context.newPage(); page.setDefaultTimeout(12000); page.on('pageerror', e => errors.push(e.message));
   await page.goto(base + '/finance/commissions'); await page.getByRole('button', { name: w.settings, exact: true }).click();
   const modal = page.locator('.commission-settings-modal'); await modal.locator('tbody tr').first().waitFor();
   if (width < 1024) assert(await modal.locator('nav').evaluate(el => el.scrollWidth <= el.clientWidth + 1), 'All tablet/mobile tabs fit without clipped labels');
   const initial = await modal.boundingBox(); assert(Math.abs(initial.width - width * .95) < 3, `95% width: ${initial.width}/${width}`);
   const noOverflow = async () => {
    assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1));
    const b = await modal.boundingBox(); assert(b.x >= -1 && b.x + b.width <= width + 1 && b.y >= -1 && b.y + b.height <= height + 1);
   };
   const nestedCheck = async () => {
    const dialog = page.getByRole('dialog').last(); const b = await dialog.boundingBox();
    assert(b.x >= -1 && b.x + b.width <= width + 1 && b.y >= -1 && b.y + b.height <= height + 1, 'Nested dialog fits viewport');
    const close = dialog.getByRole('button', { name: w.close, exact: true }); assert(await close.isVisible());
    const save = dialog.getByRole('button', { name: w.save, exact: true });
    if (await save.count()) { const box = await save.boundingBox(); assert(box.y + box.height <= height, 'Save remains accessible'); }
    return dialog;
   };
   for (let tab = 0; tab < 5; tab++) {
    await modal.locator('nav').getByRole('button', { name: w.tabs[tab], exact: true }).click(); await modal.locator(tab === 2 ? '.commission-tax-card' : 'tbody tr').first().waitFor();
    await noOverflow(); const size = await modal.boundingBox(); assert.equal(size.width, initial.width); assert.equal(size.height, initial.height);
    if (tab !== 2) {
    const headers = await modal.locator('th').evaluateAll(nodes => nodes.map(n => { const s = getComputedStyle(n); const r = document.createRange(); r.selectNodeContents(n); return { text: n.textContent, whiteSpace: s.whiteSpace, wordBreak: s.wordBreak, height: r.getBoundingClientRect().height, lineHeight: parseFloat(s.lineHeight), width: n.getBoundingClientRect().width, minWidth: parseFloat(s.minWidth) }; }));
    for (const h of headers) { assert.equal(h.whiteSpace, 'nowrap', h.text); assert.equal(h.wordBreak, 'normal'); assert(h.height <= h.lineHeight + 2, `Broken header: ${h.text}`); assert(h.width + 1 >= h.minWidth); }
    const scroll = modal.locator('.commission-settings-table-scroll'); const header = modal.locator('header').first(); const nav = modal.locator('nav');
    const headerBefore = await header.boundingBox(), navBefore = await nav.boundingBox();
    if (width >= 1024) { const actions = await modal.locator('tbody tr').first().locator('td').last().boundingBox(); const frame = await scroll.boundingBox(); assert(actions.x >= frame.x - 1 && actions.x + actions.width <= frame.x + frame.width + 1, 'Desktop actions visible without horizontal scrolling'); }
    await scroll.evaluate(el => { el.scrollTop = el.scrollHeight; });
    assert.equal((await header.boundingBox()).y, headerBefore.y); assert.equal((await nav.boundingBox()).y, navBefore.y);
    const head = await modal.locator('th').first().boundingBox(), viewport = await scroll.boundingBox(); assert(Math.abs(head.y - viewport.y - 1) < 3, 'Sticky table header');
    await scroll.evaluate(el => { el.scrollTop = 0; el.scrollLeft = 0; });
    }
    if (tab === 0) assert(await modal.getByText('0.03125%', { exact: true }).count(), 'Full precision');
    if (tab === 1) {
     const missing = modal.locator('tbody tr').filter({ hasText: 'W.Off' }); assert(await missing.getByText(w.missing, { exact: true }).isVisible()); assert.equal(await missing.getByText('0%', { exact: true }).count(), 0);
     const zero = modal.locator('tbody tr').filter({ hasText: w.zero }); assert.equal(await zero.getByText('0%', { exact: true }).count(), 1); assert(await zero.getByText('0.03125%', { exact: true }).count());
    }
    if (tab === 2) { assert.equal(await modal.locator('table').count(), 0); assert.equal(await modal.locator('.commission-tax-card dt').count(), 4); assert(await modal.getByText('2.03125%', { exact: true }).count()); }
    await page.screenshot({ path: `${out}/${language}-${width}x${height}-tab-${tab}.png` });
    // Scroll horizontally to actions, then open the actual nested dialog.
    if (tab < 4) {
     const open = modal.getByRole('button', { name: w.open, exact: true }).first(); await open.scrollIntoViewIfNeeded(); await open.click();
     const dialog = await nestedCheck();
     if (tab === 0 && width === 1440 && language === 'en') {
      await dialog.getByLabel(w.owner, { exact: true }).fill('0.03125'); await dialog.getByRole('button', { name: w.save, exact: true }).click();
      assert.equal(writes.at(-1).body.owner, .03125); assert.equal(writes.at(-1).body.collector, rules[0].collector); assert.equal(writes.at(-1).body.version, 1);
     } else await dialog.getByRole('button', { name: w.close, exact: true }).click();
    } else {
     await modal.locator('tbody tr').first().getByRole('button').first().click(); await page.getByRole('option', { name: w.commission, exact: true }).click();
     const dialog = await nestedCheck(); await dialog.getByRole('button', { name: w.close, exact: true }).click();
    }
    await modal.getByRole('button', { name: w.history, exact: true }).first().click(); const historyDialog = await nestedCheck();
    await historyDialog.getByText('0.03125', { exact: true }).waitFor({ state: 'visible' });
    if (tab === 0) await page.screenshot({ path: `${out}/${language}-${width}x${height}-history.png` });
    await historyDialog.getByRole('button', { name: w.close, exact: true }).click();
    passed.push(`${language} ${width}x${height}: ${w.tabs[tab]}, scrolling, precision, actions, edit/history dialogs`);
   }
   if (language === 'ar' && width === 390) {
    lookups.canManage = false; await page.reload(); await page.getByRole('button', { name: w.settings, exact: true }).click(); await modal.locator('tbody tr').first().waitFor();
    for (let tab = 0; tab < 5; tab++) {
     await modal.locator('nav').getByRole('button', { name: w.tabs[tab], exact: true }).click();
     assert.equal(await modal.getByRole('button', { name: w.open, exact: true }).count(), 0, 'No edit action without manage permission');
     if (tab === 4) assert(await modal.locator('tbody tr').first().getByRole('button').first().isDisabled());
    }
    lookups.canManage = true; passed.push('Read-only permissions preserved across all five tabs');
   }
   await context.close(); console.log('PASS', language, `${width}x${height}`, 'all five settings tabs');
  }
  assert.deepEqual(errors, []); assert.equal(writes.length, 1, 'Browsing and cancelled dialogs never write data');
  fs.writeFileSync(`${out}/results.json`, JSON.stringify({ passed, errors, writes }, null, 2)); console.log('PASS', passed.length, 'settings layouts');
 } finally { await browser.close(); }
})().catch(e => { console.error(e); process.exit(1); });
