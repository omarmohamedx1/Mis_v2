const { chromium } = require(process.env.MIS_PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const base = process.env.MIS_SCORE_UI_URL || 'http://127.0.0.1:5197';
const api = process.env.MIS_SCORE_API || 'http://127.0.0.1:5196/api';
const token = process.env.MIS_SCORE_TOKEN;
const actor = process.env.MIS_SCORE_ACTOR;
const scopes = JSON.parse(process.env.MIS_SCORE_SCOPES || '[]');
const originalOrganizations = JSON.parse(process.env.MIS_SCORE_ORIGINAL_ORGANIZATIONS || '[]');
const output = process.env.MIS_SCORE_OUT || '.runtime/score-all';
const testChrome = process.env.MIS_TEST_CHROME
  || path.join(process.env.LOCALAPPDATA || '', 'Google', 'Chrome', 'Application', 'chrome.exe');
const localOrigins = new Set([new URL(base).origin, new URL(api).origin]);
const classifications = {
  ACT: ['LOAN', 'VISA', 'AUTO'],
  WO: ['LOAN', 'VISA', 'AUTO'],
  CORP: ['ACT', 'WO'],
};
for (const url of [base, api]) assert(['127.0.0.1', 'localhost'].includes(new URL(url).hostname), 'Local hosts only');
assert(token && actor && scopes.length > 0, 'Isolated Score test credentials and scopes are required');
assert(fs.existsSync(testChrome), 'Local Chrome executable is unavailable');

const failures = [];
const responses = [];
const passed = [];

async function request(pathname, method = 'GET', body) {
  const response = await fetch(api + pathname, {
    method,
    headers: {
      Authorization: `Bearer ${token}`,
      'Accept-Language': 'en',
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    ...(body ? { body: JSON.stringify(body) } : {}),
  });
  const text = await response.text();
  assert(response.ok, `${method} ${pathname}: HTTP ${response.status} ${text.slice(0, 400)}`);
  return text ? JSON.parse(text) : null;
}

function dashboardPath(scope) {
  return `/collections/score/organizations/${scope.organizationId}/${scope.portfolioType}/portfolios/${scope.portfolioId}`;
}

function dashboardSection(page, bucket) {
  return page.locator('article').filter({ has: page.locator(`button[aria-controls="${bucket}-table"]`) }).first();
}

async function expandBucket(page, bucket) {
  const button = page.locator(`button[aria-controls="${bucket}-table"]`);
  if (await button.getAttribute('aria-expanded') !== 'true') await button.click();
  return page.locator(`#${bucket}-table`);
}

async function choosePeriod(page, period) {
  const trigger = page.getByRole('button', { name: 'Reporting period', exact: true });
  if (await trigger.getAttribute('data-tooltip') !== period) {
    await trigger.click();
    await page.getByRole('option', { name: period, exact: true }).click();
  }
  await page.waitForFunction(value => document.querySelector('button[aria-label="Reporting period"]')?.getAttribute('data-tooltip') === value, period);
}

async function addDeskThroughUi(page, organizationId, organizationCode, primary, sub) {
  await page.getByRole('button', { name: 'Add portfolio', exact: true }).first().click();
  await page.getByLabel('Select bank / company').click();
  await page.getByRole('option', { name: new RegExp(organizationCode) }).click();
  await page.getByLabel('Collection desk').click();
  await page.getByRole('option', { name: new RegExp(primary) }).click();
  await page.getByLabel('Product / segment').click();
  await page.getByRole('option', { name: new RegExp(sub) }).click();
  await page.getByRole('button', { name: 'Submit', exact: true }).click();
  await page.getByText('Portfolio is ready. Existing classifications are reused without duplicates.', { exact: true }).last().waitFor();
}

async function editAndSave(page, bucket, values, successText) {
  const section = dashboardSection(page, bucket);
  await section.getByRole('button', { name: /Edit Numbers|تعديل الأرقام/ }).click();
  for (const [label, value] of values) await section.getByLabel(label).fill(value);
  await section.getByRole('button', { name: /Save|حفظ/, exact: true }).click();
  await page.getByText(successText, { exact: true }).waitFor();
}

(async () => {
  const browser = await chromium.launch({ executablePath: testChrome, headless: true });
  let context;
  try {
    const newCode = `SCORE-UI-${Date.now()}`;
    const createdOrganization = await request('/collections/configuration/clients', 'POST', {
      code: newCode,
      nameArabic: 'شركة اختبار التقييم',
      nameEnglish: 'Score UI Test Company',
      organizationType: 'CONSUMER_FINANCE',
      isActive: true,
    });
    const emptyPortfolios = await request(`/collections/score/organizations/${createdOrganization.id}/portfolios`);
    assert.equal(emptyPortfolios.length, 0, 'Score discovery must not invent portfolios');

    context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
    await context.addInitScript(({ accessToken, userId }) => {
      localStorage.setItem('mis.auth', JSON.stringify({
        accessToken,
        user: {
          id: userId,
          username: 'isolated-score-browser',
          email: '',
          loginCode: 'SCORE-UI',
          fullName: 'Isolated Score Browser',
          department: 'COLLECTIONS',
          role: 'Admin',
          roles: ['Admin'],
          permissions: ['*'],
        },
      }));
      if (!localStorage.getItem('mis.language')) localStorage.setItem('mis.language', 'en');
    }, { accessToken: token, userId: actor });
    await context.route('**/*', route => {
      const request = route.request();
      if (!localOrigins.has(new URL(request.url()).origin)) return route.abort();
      return route.continue();
    });

    const page = await context.newPage();
    page.setDefaultTimeout(20000);
    page.on('pageerror', error => failures.push(error.message));
    page.on('response', response => {
      if (response.url().startsWith(api)) {
        const entry = { method: response.request().method(), status: response.status(), url: response.url() };
        responses.push(entry);
        if (!response.ok()) void response.text().then(body => { entry.body = body; });
      }
    });

    await page.goto(`${base}/collections/score`);
    await page.getByRole('heading', { name: 'Score', exact: true }).waitFor();
    const listedOrganizations = await request('/collections/score/organizations');
    let originalDashboardCount = 0;
    let classificationDashboardCount = 0;
    let idempotenceVerified = false;
    for (const original of originalOrganizations) {
      const organization = listedOrganizations.find(item => item.id === original.id && item.code === original.code);
      assert(organization, `Original organization ${original.code} must be listed`);
      await page.goto(`${base}/collections/score/${organization.id}`);
      await page.locator('[data-score-classification]').first().waitFor();
      const scorePrimaries = await page.locator('[data-score-classification]')
        .evaluateAll(items => items.map(item => item.getAttribute('data-score-classification')));
      assert.deepEqual([...scorePrimaries].sort(), Object.keys(classifications).sort(),
        `${original.code} Score primary navigation`);

      const sourceRoot = organization.organizationType === 'BANK'
        ? '/banks'
        : organization.organizationType === 'CONSUMER_FINANCE'
          ? '/installment-companies'
          : null;
      if (sourceRoot) {
        await page.goto(`${base}${sourceRoot}/${organization.id}`);
        const sourcePrimaryLinks = page.locator(`a[href^="${sourceRoot}/${organization.id}/"]`);
        await sourcePrimaryLinks.first().waitFor();
        const sourcePrimaries = await sourcePrimaryLinks
          .evaluateAll(items => items.map(item => item.getAttribute('href').split('/').pop().toUpperCase()));
        assert.deepEqual([...sourcePrimaries].sort(), Object.keys(classifications).sort(),
          `${original.code} module primary navigation`);
      }

      const portfolios = await request(`/collections/score/organizations/${organization.id}/portfolios`);
      for (const portfolio of portfolios) {
        const type = (portfolio.primaryClassification || 'GENERAL').toLowerCase();
        await page.goto(`${base}/collections/score/${organization.id}/${type}/portfolios/${portfolio.id}`);
        await page.getByRole('heading', { name: 'Score Dashboard', exact: true }).waitFor();
        await page.waitForFunction(() => document.querySelectorAll('button[aria-controls^="BKT"]').length === 6);
        assert.equal(await page.locator('button[aria-controls^="BKT"]').count(), 6,
          `${original.code}/${portfolio.code} must render all six BKT sections`);
        originalDashboardCount += 1;
      }
      for (const [primary, subdivisions] of Object.entries(classifications)) {
        await page.goto(`${base}/collections/score/${organization.id}/${primary.toLowerCase()}`);
        await page.locator('[data-score-subclassification]').first().waitFor();
        const scoreSubdivisions = await page.locator('[data-score-subclassification]')
          .evaluateAll(items => items.map(item => item.getAttribute('data-score-subclassification')));
        assert.deepEqual([...scoreSubdivisions].sort(), [...subdivisions].sort(),
          `${original.code}/${primary} Score subdivisions`);

        if (sourceRoot) {
          await page.goto(`${base}${sourceRoot}/${organization.id}/${primary.toLowerCase()}`);
          const sourceSubdivisionLinks = page.locator(`a[href^="${sourceRoot}/${organization.id}/${primary.toLowerCase()}/"]`);
          await sourceSubdivisionLinks.first().waitFor();
          const sourceSubdivisions = await sourceSubdivisionLinks
            .evaluateAll(items => items.map(item => item.getAttribute('href').split('/').pop().toUpperCase()));
          assert.deepEqual([...sourceSubdivisions].sort(), [...subdivisions].sort(),
            `${original.code}/${primary} module subdivisions`);
        }

        for (const subdivision of subdivisions) {
          await page.goto(`${base}/collections/score/${organization.id}/${primary.toLowerCase()}`);
          const existedBeforeNavigation = portfolios.some(portfolio =>
            portfolio.primaryClassification === primary && portfolio.subClassification === subdivision);
          await page.locator(`[data-score-subclassification="${subdivision}"]`).click();
          try {
            await page.waitForFunction(() => /\/portfolios\/[0-9a-f-]+$/i.test(location.pathname));
          } catch (error) {
            console.error(JSON.stringify({
              organization: original.code,
              primary,
              subdivision,
              currentUrl: page.url(),
              pageText: await page.locator('body').innerText(),
              recentResponses: responses.slice(-10),
            }, null, 2));
            throw error;
          }
          await page.getByRole('heading', { name: 'Score Dashboard', exact: true }).waitFor();
          await page.waitForFunction(() => document.querySelectorAll('button[aria-controls^="BKT"]').length === 6);
          const portfolioId = new URL(page.url()).pathname.split('/portfolios/').pop();
          const dashboard = await request(
            `/collections/score/organizations/${organization.id}/${primary}/portfolios/${portfolioId}?reportingPeriod=2026-11`,
          );
          assert.equal(dashboard.portfolio.primaryClassification, primary);
          assert.equal(dashboard.portfolio.subClassification, subdivision);
          assert.equal(dashboard.buckets.length, 6);
          if (!idempotenceVerified && !existedBeforeNavigation) {
            const repeated = await request(
              `/collections/score/organizations/${organization.id}/${primary}/subdivisions/${subdivision}`,
              'POST',
            );
            assert.equal(repeated.id, portfolioId, 'Repeated initialization must reuse the same portfolio');
            idempotenceVerified = true;
          }
          classificationDashboardCount += 1;
        }
      }
    }
    assert(originalDashboardCount > 0, 'At least one original portfolio dashboard must be exercised');
    passed.push(`All ${originalDashboardCount} original dashboards and ${classificationDashboardCount} valid subdivision dashboards render BKT1–BKT6`);
    passed.push('Every bank and financing-company Score hierarchy matches its visible module navigation');
    passed.push('Opening a missing subdivision initializes one portfolio safely and reuses it on repeat');

    await page.goto(`${base}/collections/score`);
    await page.getByRole('heading', { name: 'Score', exact: true }).waitFor();
    await page.getByRole('tab', { name: /Collection Companies/ }).click();
    await page.getByRole('searchbox', { name: 'Search organizations by name' }).fill('Score UI Test Company');
    await page.locator(`a[href="/collections/score/${createdOrganization.id}"]`).click();
    await page.locator(`[data-score-classification="ACT"]`).waitFor();
    assert.equal(await page.locator('[data-score-classification]').count(), 3);
    assert.equal((await request(`/collections/score/organizations/${createdOrganization.id}/portfolios`)).length, 0);
    passed.push('New financing company immediately shows all valid Score classifications without creating portfolios');

    await page.locator('a[href="/collections/settings"]').click();
    await page.getByRole('tab', { name: /Portfolios/ }).click();
    await page.waitForFunction(() => new URL(location.href).searchParams.get('tab') === 'portfolios');
    await page.getByLabel('Search by name or code…').fill(newCode);
    await page.waitForFunction(code => {
      const organizations = [...document.querySelectorAll('section')]
        .filter(section => section.querySelector(':scope > header [data-bidi="ltr"]'));
      const matches = organizations.filter(section => section.querySelector(':scope > header [data-bidi="ltr"]')?.textContent?.trim() === code);
      return organizations.length === 1 && matches.length === 1 && matches[0].querySelectorAll('article').length === 0;
    }, newCode);
    assert.equal(await page.getByText('ACT · LOAN', { exact: true }).count(), 0,
      'Unconfigured subdivisions must not be shown as existing portfolios');
    await addDeskThroughUi(page, createdOrganization.id, newCode, 'ACT', 'LOAN');
    await addDeskThroughUi(page, createdOrganization.id, newCode, 'ACT', 'VISA');

    let configuration = await request('/collections/configuration');
    let createdPortfolios = configuration.portfolios.filter(item => item.organizationId === createdOrganization.id);
    assert.equal(createdPortfolios.length, 2);
    const actLoan = createdPortfolios.find(item => item.primaryClassification === 'ACT' && item.subClassification === 'LOAN');
    const actVisa = createdPortfolios.find(item => item.primaryClassification === 'ACT' && item.subClassification === 'VISA');
    assert(actLoan && actVisa);
    const firstEnsure = await request('/collections/configuration/desks', 'POST', {
      organizationId: createdOrganization.id,
      primaryClassification: 'ACT',
      subClassification: 'LOAN',
    });
    const secondEnsure = await request('/collections/configuration/desks', 'POST', {
      organizationId: createdOrganization.id,
      primaryClassification: 'ACT',
      subClassification: 'LOAN',
    });
    assert.equal(firstEnsure.id, secondEnsure.id);
    configuration = await request('/collections/configuration');
    assert.equal(configuration.portfolios.filter(item => item.organizationId === createdOrganization.id).length, 2);
    passed.push('Settings reflects configured portfolios only; explicit creation is duplicate-safe');

    await page.locator('a[href="/collections/score"]').click();
    await page.getByRole('tab', { name: /Collection Companies/ }).click();
    await page.getByRole('searchbox', { name: 'Search organizations by name' }).fill('Score UI Test Company');
    await page.locator(`a[href="/collections/score/${createdOrganization.id}"]`).click();
    await page.locator(`a[href="/collections/score/${createdOrganization.id}/act"]`).click();
    await page.locator(`a[href="/collections/score/${createdOrganization.id}/act/portfolios/${actLoan.id}"]`).click();

    const scorePeriods = await request(`${dashboardPath({
      organizationId: createdOrganization.id,
      portfolioType: 'ACT',
      portfolioId: actLoan.id,
    })}/periods`);
    const currentPeriod = scorePeriods.currentPeriod;
    assert.match(currentPeriod, /^\d{4}-\d{2}$/);
    const scorePath = dashboardPath({ organizationId: createdOrganization.id, portfolioType: 'ACT', portfolioId: actLoan.id });
    await page.getByRole('heading', { name: 'Score Dashboard', exact: true }).waitFor();
    assert.equal(await page.locator('#BKT1-table').count(), 0, 'BKT sections start collapsed');
    for (const [bucket, rowCount] of [['BKT1', 4], ['BKT2', 5], ['BKT3', 5], ['BKT4', 5], ['BKT5', 5], ['BKT6', 2]]) {
      const table = await expandBucket(page, bucket);
      assert.equal(await table.locator('tbody tr').count(), rowCount, `${bucket} category rows`);
      assert.equal(await table.locator('thead th').count(), 10, `${bucket} table columns`);
    }
    assert((await page.getByText('Unavailable', { exact: true }).count()) >= 3,
      'Missing source data must remain unavailable rather than showing zero.');
    await page.getByRole('status').filter({
      hasText: 'Bind a complete opening-month file and reconciled payment source.',
    }).waitFor();
    passed.push('New portfolio shows six expandable BKT sections, existing classifications/columns, and missing data as unavailable');

    await editAndSave(page, 'BKT1', [
      ['Norm · % Target', '12'],
      ['Fwd · % Target', '48'],
      ['Fwd · Weight', '11'],
    ], 'Score values saved.');
    await page.reload();
    await page.getByRole('heading', { name: 'Score Dashboard', exact: true }).waitFor();
    let savedDashboard = await request(`${scorePath}?reportingPeriod=${currentPeriod}`);
    const bkt1 = savedDashboard.buckets.find(item => item.code === 'BKT1');
    assert.equal(bkt1.categories.find(item => item.category === 'NORM').targetPercent, 12);
    assert.equal(bkt1.categories.find(item => item.category === 'FWD').targetPercent, 48);
    assert.equal(bkt1.categories.find(item => item.category === 'FWD').weight, 11);
    passed.push('English navigation, target/weight editing, save, and browser refresh persist the selected scope');

    const [yearText, monthText] = currentPeriod.split('-');
    const previousDate = new Date(Date.UTC(Number(yearText), Number(monthText) - 2, 1));
    const otherPeriod = `${previousDate.getUTCFullYear()}-${String(previousDate.getUTCMonth() + 1).padStart(2, '0')}`;
    await page.getByLabel('New reporting month').fill(otherPeriod);
    await page.getByRole('button', { name: 'Open month', exact: true }).click();
    await choosePeriod(page, otherPeriod);
    savedDashboard = await request(`${scorePath}?reportingPeriod=${otherPeriod}`);
    const otherMonthBkt1 = savedDashboard.buckets.find(item => item.code === 'BKT1');
    assert.equal(otherMonthBkt1.categories.find(item => item.category === 'NORM').targetPercent, null);
    assert.equal(otherMonthBkt1.categories.find(item => item.category === 'FWD').targetPercent, null);
    await choosePeriod(page, currentPeriod);

    const siblingDashboard = await request(`${dashboardPath({
      organizationId: createdOrganization.id,
      portfolioType: 'ACT',
      portfolioId: actVisa.id,
    })}?reportingPeriod=${currentPeriod}`);
    assert.equal(siblingDashboard.buckets[0].categories.find(item => item.category === 'NORM').targetPercent, null);
    const adib = (await request('/collections/score/organizations')).find(item => item.code === 'ADIB');
    assert(adib, 'Existing ADIB organization must be present in the isolated copy');
    const adibPortfolios = await request(`/collections/score/organizations/${adib.id}/portfolios`);
    const adibActLoan = adibPortfolios.find(item => item.primaryClassification === 'ACT' && item.subClassification === 'LOAN');
    assert(adibActLoan);
    const adibDashboard = await request(`${dashboardPath({
      organizationId: adib.id,
      portfolioType: 'ACT',
      portfolioId: adibActLoan.id,
    })}?reportingPeriod=${currentPeriod}`);
    assert.equal(adibDashboard.buckets[0].categories.find(item => item.category === 'NORM').targetPercent, null);
    passed.push('Target configuration is isolated by month, sibling portfolio, and organization');

    await page.getByRole('button', { name: 'العربية', exact: true }).click();
    await page.getByRole('heading', { name: 'لوحة التقييم', exact: true }).waitFor();
    assert((await page.locator('[dir="rtl"]').count()) > 0, 'Arabic page must be RTL');
    const mobileDashboard = await request(`${dashboardPath({
      organizationId: createdOrganization.id,
      portfolioType: 'ACT',
      portfolioId: actVisa.id,
    })}?reportingPeriod=${currentPeriod}`);
    assert.equal(mobileDashboard.buckets.length, 6);
    await page.locator('a[href="/collections/score"]').click();
    await page.getByRole('tab', { name: /شركات التحصيل/ }).click();
    await page.getByRole('searchbox', { name: 'البحث عن جهة بالاسم' }).fill('Score UI Test Company');
    await page.locator(`a[href="/collections/score/${createdOrganization.id}"]`).click();
    await page.locator(`a[href="/collections/score/${createdOrganization.id}/act"]`).click();
    await page.locator(`a[href="/collections/score/${createdOrganization.id}/act/portfolios/${actVisa.id}"]`).click();
    await page.getByRole('heading', { name: 'لوحة التقييم', exact: true }).waitFor();
    await editAndSave(page, 'BKT1', [
      ['NORM · منتظم · نسبة المستهدف', '14'],
      ['FWD · انتقال لشريحة أعلى · نسبة المستهدف', '46'],
      ['FWD · انتقال لشريحة أعلى · الوزن', '12'],
    ], 'تم حفظ قيم التقييم.');
    await page.reload();
    await page.getByRole('heading', { name: 'لوحة التقييم', exact: true }).waitFor();
    const arabicBkt1 = await request(`${dashboardPath({
      organizationId: createdOrganization.id,
      portfolioType: 'ACT',
      portfolioId: actVisa.id,
    })}?reportingPeriod=${currentPeriod}`);
    assert.equal(arabicBkt1.buckets[0].categories.find(item => item.category === 'NORM').targetPercent, 14);
    assert.equal(arabicBkt1.buckets[0].categories.find(item => item.category === 'FWD').weight, 12);
    await expandBucket(page, 'BKT1');
    await page.setViewportSize({ width: 390, height: 844 });
    const tableOverflow = await page.locator('#BKT1-table .overflow-x-auto').evaluate(element => ({
      clientWidth: element.clientWidth,
      scrollWidth: element.scrollWidth,
    }));
    assert(tableOverflow.scrollWidth > tableOverflow.clientWidth, 'Mobile Score table must remain horizontally scrollable');
    assert((await page.locator('#BKT1-table thead th').count()) === 10);
    passed.push('Arabic RTL navigation/edit/save/refresh and mobile table visibility verified');

    assert.deepEqual(failures, []);
    assert(responses.some(item => item.method === 'POST' && item.status === 201), 'Portfolio creation must use the real API');
    assert(responses.some(item => item.method === 'PUT' && item.status === 200), 'Score saves must use the real API');
    assert(responses.every(item => item.status >= 200 && item.status < 400), 'Unexpected API error response');
    const result = { passed, pageErrors: failures, apiResponses: responses.length, newOrganizationCode: newCode };
    fs.mkdirSync(output, { recursive: true });
    fs.writeFileSync(path.join(output, 'browser-results.json'), JSON.stringify(result, null, 2));
    console.log(JSON.stringify(result, null, 2));
  } finally {
    await context?.close();
    await browser.close();
  }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
