const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const ts = require('typescript');
const source = readFileSync(resolve(__dirname, '../src/features/accounting/services/validateProfitLossReport.ts'), 'utf8');
const compiled = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText;
const exportsObject = {};
new Function('exports', compiled)(exportsObject);
const { validateProfitLossReport, InvalidProfitLossReportError } = exportsObject;
const from = '2026-11-01', to = '2026-11-30';
const category = (key, amount) => ({ category: key, amount, transactions: [{ date: from, journalNumber: null, description: 'Test', amount }] });
const valid = () => ({ from, to, totalClaims: 500000, totalExpenses: 200000, netProfitLoss: 300000,
  claimCategories: [category('CLAIMS', 500000)], expenseCategories: [category('OTHER', 200000)] });
test('valid claims report and genuine empty report retain numeric totals', () => {
  const report = valid(); assert.equal(validateProfitLossReport(report, from, to), report);
  assert.equal(validateProfitLossReport({ from, to, totalClaims: 0, totalExpenses: 0, netProfitLoss: 0,
    claimCategories: [], expenseCategories: [] }, from, to).totalClaims, 0);
});
test('old API contract is rejected, never mapped from revenue to claims', () => {
  assert.throws(() => validateProfitLossReport({ from, to, totalRevenue: 500000, totalExpenses: 200000,
    netProfitLoss: 300000, revenueCategories: [category('REVENUE', 500000)], expenseCategories: [category('OTHER', 200000)] }, from, to), InvalidProfitLossReportError);
});
test('missing, null, string, NaN and infinite monetary data are errors, not zero', () => {
  for (const value of [undefined, null, '500000', NaN, Infinity]) {
    for (const field of ['totalClaims', 'totalExpenses', 'netProfitLoss']) {
      assert.throws(() => validateProfitLossReport({ ...valid(), [field]: value }, from, to), InvalidProfitLossReportError);
    }
  }
  for (const value of [undefined, null, [], {}]) assert.throws(() => validateProfitLossReport(value, from, to), InvalidProfitLossReportError);
});
test('mismatched periods, breakdowns and calculations are rejected', () => {
  for (const change of [{ from: '2025-11-01' }, { claimCategories: null }, { claimCategories: [] },
    { netProfitLoss: 1 }, { expenseCategories: [category('OTHER', 10)] }]) {
    assert.throws(() => validateProfitLossReport({ ...valid(), ...change }, from, to), InvalidProfitLossReportError);
  }
});
test('negative profit remains a loss', () => {
  const report = { ...valid(), totalClaims: 100000, claimCategories: [category('CLAIMS', 100000)], netProfitLoss: -100000 };
  assert.equal(validateProfitLossReport(report, from, to).netProfitLoss, -100000);
});
test('income uses its own total less expenses and rejects missing/incompatible totals', () => {
  const valid = { totalCompanyIncome: 300000, expenses: 200000, companyIncome: 100000 };
  assert.equal(exportsObject.validateCompanyIncomeSummary(valid), valid);
  for (const value of [null, {}, { ...valid, totalCompanyIncome: undefined }, { ...valid, companyIncome: 500000 }])
    assert.throws(() => exportsObject.validateCompanyIncomeSummary(value));
});
