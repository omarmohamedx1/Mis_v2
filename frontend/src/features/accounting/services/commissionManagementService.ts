import { apiClient, downloadApiFile, requestFormData } from '../../../services/apiClient';
import type { CommissionBankDistribution } from '../types/commissions';
import type { CommissionAdvance, CommissionAutomatic, CommissionImport, CommissionInput, CommissionLookups, CommissionPage, CommissionPreview, CommissionRecipient, CommissionRule, CommissionView } from '../types/commissions';
const root = '/accounting/commissions';
export type CommissionFilter = Record<string, string | number | undefined>;
export const commissionService = {
  list: (params: CommissionFilter) => apiClient.get<CommissionPage>(root, { params }).then(r => r.data),
  lookups: () => apiClient.get<CommissionLookups>(`${root}/lookups`).then(r => r.data),
  preview: (input: CommissionInput) => apiClient.post<CommissionPreview>(`${root}/preview`, input).then(r => r.data),
  save: (id: string | undefined, input: CommissionInput) => (id ? apiClient.put<CommissionView>(`${root}/${id}`, input) : apiClient.post<CommissionView>(root, input)).then(r => r.data),
  action: (row: CommissionView, operation: string, reason?: string, expenseAccountId?: string) => apiClient.post<CommissionView>(`${root}/${row.id}/action`, { operation, revision: row.revision, confirmed: true, reason, expenseAccountId: expenseAccountId || null }).then(r => r.data),
  rules: () => apiClient.get<CommissionRule[]>(`${root}/rules`).then(r => r.data),
  bankDistributions: () => apiClient.get<CommissionBankDistribution[]>(`${root}/rules/distributions`).then(r => r.data),
  saveRule: (input: CommissionRule) => apiClient.post<CommissionRule>(`${root}/rules`, input).then(r => r.data),
  deleteRule: (id: string) => apiClient.delete(`${root}/rules/${id}`),
  history: (id: string) => apiClient.get<{ action: string; createdAt: string; beforeJson: string; afterJson: string; actorName: string; reason?: string }[]>(`${root}/history/${id}`).then(r => r.data),
  advances: (employeeId?: string) => apiClient.get<CommissionAdvance[]>(`${root}/advances`, { params: { employeeId } }).then(r => r.data),
  classify: (id: string, classification: string) => apiClient.put(`${root}/advances/${id}/classification`, { classification }),
  recipients: () => apiClient.get<CommissionRecipient[]>(`${root}/recipients`).then(r => r.data),
  saveRecipient: (input: CommissionRecipient) => apiClient.post<CommissionRecipient>(`${root}/recipients`, input).then(r => r.data),
  automatic: (year: number, month: number, category: string) => apiClient.post<CommissionAutomatic>(`${root}/automatic/preview`, { year, month, category }).then(r => r.data),
  batch: (inputs: CommissionInput[], importing = false) => apiClient.post(`${root}/batch`, { inputs, importKeys: importing ? inputs.map(x => x.previewHash) : [] }),
  import: (file: File, category: string, year: number) => { const data = new FormData(); data.append('file', file); data.append('category', category); data.append('year', String(year)); return requestFormData<CommissionImport>(`${root}/import/preview`, data); },
  export: (kind: string, params: CommissionFilter) => downloadApiFile(`${root}/export/${kind}`, `MIS-Commissions-${kind}.xlsx`, { params }),
  errors: (data: CommissionImport) => downloadApiFile(`${root}/import/errors`, 'Commission-import-errors.xlsx', { method: 'post', data }),
};
