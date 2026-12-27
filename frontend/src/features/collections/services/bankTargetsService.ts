import { apiClient } from '../../../services/apiClient';
import type { BankTargets, BankTargetScope, BankTargetValues } from '../types/bankTargets';
import type { FinancialTargetDashboard, FinancialTargetDetail, FinancialTargetPortfolio } from '../types/financialTargets';

function path(s: BankTargetScope) {
  return `/collections/bank-targets/${s.organizationId}/${s.portfolioType}/${s.portfolioId}/${encodeURIComponent(s.period)}`;
}
export const bankTargetsService = {
  financialDashboard: async (period: string) => (await apiClient.get<FinancialTargetDashboard>('/collections/score/targets/financial', { params: { period } })).data,
  financialGet: async (scope: { organizationId: string; portfolioId: string; portfolioType: string; period: string }) =>
    (await apiClient.get<FinancialTargetDetail>(`/collections/score/targets/financial/${scope.organizationId}/${scope.portfolioType}/${scope.portfolioId}/${encodeURIComponent(scope.period)}`)).data,
  financialSave: async (scope: { organizationId: string; portfolioId: string; portfolioType: string; period: string },
    request: { expectedVersion: string | null; rates: { segment: string; targetPercent: number | null }[]; reason: string }) =>
    (await apiClient.put<FinancialTargetDetail>(`/collections/score/targets/financial/${scope.organizationId}/${scope.portfolioType}/${scope.portfolioId}/${encodeURIComponent(scope.period)}`, request)).data,
  financialAction: async (scope: { organizationId: string; portfolioId: string; portfolioType: string; period: string },
    action: 'review' | 'approve' | 'close', version: string, reason: string) =>
    (await apiClient.post<FinancialTargetDetail>(`/collections/score/targets/financial/${scope.organizationId}/${scope.portfolioType}/${scope.portfolioId}/${encodeURIComponent(scope.period)}/${action}`, { expectedVersion: version, reason })).data,
  exportFinancialTargets: async (rows: FinancialTargetPortfolio[], period: string) => {
    const header = ['Organization', 'Division', 'Period', 'Segment', 'Arrears', 'Target %', 'Target Amount', 'Achieved', 'Remaining', 'Achievement %', 'Status'];
    const quote = (value: string | number | null) => `"${String(value ?? '').replaceAll('"', '""')}"`;
    const lines = rows.flatMap(row => row.segments.map(segment => [
      row.organizationNameEnglish, row.division ?? row.portfolioNameEnglish, period, segment.code,
      segment.arrears, segment.targetPercent, segment.targetAmount, segment.achieved, segment.remaining,
      segment.achievementPercent, row.status,
    ].map(quote).join(',')));
    const blob = new Blob(['\uFEFF', [header.map(quote).join(','), ...lines].join('\r\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url; anchor.download = `targets-${period}.csv`; anchor.click(); URL.revokeObjectURL(url);
  },
  template: async () => (await apiClient.get<BankTargetValues>('/collections/bank-targets/template')).data,
  get: async (scope: BankTargetScope) => (await apiClient.get<BankTargets>(path(scope))).data,
  save: async (scope: BankTargetScope, values: BankTargetValues, expectedVersion: string | null) =>
    (await apiClient.put<BankTargets>(path(scope), { values, expectedVersion })).data,
  copy: async (scope: BankTargetScope) => (await apiClient.post<BankTargets>(`${path(scope)}/copy-previous`)).data,
  review: async (scope: BankTargetScope, expectedVersion: string, approve: boolean) =>
    (await apiClient.post<BankTargets>(`${path(scope)}/${approve ? 'approve' : 'review'}`, { expectedVersion })).data,
};
