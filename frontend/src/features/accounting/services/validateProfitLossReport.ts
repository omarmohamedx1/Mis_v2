import type { BookSummary, ProfitLossReport } from '../types/book';

export class InvalidProfitLossReportError extends Error {
  constructor() { super('Invalid or incompatible profit and loss response.'); }
}

const record = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);
const amount = (value: unknown): value is number => typeof value === 'number' && Number.isFinite(value);
const matches = (a: number, b: number) => Math.abs(a - b) < 0.005;

export function validateCompanyIncomeSummary(value: BookSummary): BookSummary {
  if (!record(value) || !amount(value.totalCompanyIncome) || !amount(value.expenses) || !amount(value.companyIncome)
    || !matches(value.totalCompanyIncome - value.expenses, value.companyIncome)) {
    throw new Error('Invalid or incompatible company income summary.');
  }
  return value;
}

// Reject old revenue-based contracts rather than presenting revenue as claims or
// turning missing/invalid financial data into zero.
export function validateProfitLossReport(value: unknown, from: string, to: string): ProfitLossReport {
  const invalid = () => { throw new InvalidProfitLossReportError(); };
  if (!record(value) || value.from !== from || value.to !== to
    || !amount(value.totalClaims) || !amount(value.totalExpenses) || !amount(value.netProfitLoss)) return invalid();
  const validateCategories = (categories: unknown, total: number) => {
    if (!Array.isArray(categories)) return invalid();
    let sum = 0;
    for (const category of categories) {
      if (!record(category) || typeof category.category !== 'string' || !amount(category.amount)
        || !Array.isArray(category.transactions)) return invalid();
      let detailSum = 0;
      for (const transaction of category.transactions) {
        if (!record(transaction) || !amount(transaction.amount)
          || typeof transaction.description !== 'string' || typeof transaction.date !== 'string'
          || !/^\d{4}-\d{2}-\d{2}$/.test(transaction.date) || transaction.date < from || transaction.date > to
          || (transaction.journalNumber != null && typeof transaction.journalNumber !== 'string')) return invalid();
        detailSum += transaction.amount;
      }
      if (!matches(detailSum, category.amount)) return invalid();
      sum += category.amount;
    }
    if (!matches(sum, total)) return invalid();
  };
  validateCategories(value.claimCategories, value.totalClaims);
  validateCategories(value.expenseCategories, value.totalExpenses);
  if (!matches(value.totalClaims - value.totalExpenses, value.netProfitLoss)) return invalid();
  return value as unknown as ProfitLossReport;
}
