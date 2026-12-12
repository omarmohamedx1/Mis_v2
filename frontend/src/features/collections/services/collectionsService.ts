import { apiClient, downloadApiFile, requestFormData } from '../../../services/apiClient';
import { loadAllPages, withoutPaging } from '../../../utils/loadAllPages';
import type { Activity, AssignmentPreview, AutoAssignmentPreview, BankCustomerDetails, BankCustomerImportMapping, BankCustomerImportPreview, BankCustomerImportResult, BankCustomerImportUpload, BankCustomerPage, BankDirectoryItem, BankDistributionImportMapping, BankDistributionImportPreview, BankDistributionImportResult, BankDistributionImportUpload, BankPortfolioImport, BankPortfolioImportConfirmResult, BankPortfolioImportDataPreview, BankPortfolioImportPage, BankPortfolioReplacementPreview, BucketConfiguration, CaseDetails, CaseFilters, ClientCard, ClientConfiguration, CollectionAttachment, CollectionCase, CollectionCollectorDashboard, CollectionCreditorDashboard, CollectionDashboard, CollectorLookup, CollectionAudit, CollectionReport, CollectionsConfiguration, Complaint, FieldVisit, FieldVisitDetails, FieldVisitFilterOptions, FieldVisitScheduleOptions, FieldVisitSummary, ImportBatch, ImportedCollectorLinkResult, ImportPreview, NationalIdLookup, PagedResult, PaymentDetails, PaymentFilterOptions, PaymentItem, PaymentSummary, PortfolioConfiguration, PortfolioLookup, PromiseItem, SaveBucketConfiguration, SaveClientConfiguration, SavePortfolioConfiguration, WorkQueue } from '../types/collections';
import type { ArchiveCaseDetails, ArchiveCasePage, ArchivePortfolioPage, ArchiveSummary, AutoDistributionPreview, BankActivityCaseLookup, BankActivityDetails, BankActivityItem, BankActivityPage, BankActivitySummary, BankComplaintCase, BankComplaintDetails, BankComplaintEmployee, BankComplaintPage, BankComplaintSummary, BankDcrCollector, BankDcrItem, BankDcrPage, BankPortfolioAssignmentPreview, BankPortfolioCaseDetails, BankPortfolioCasePage, BankPortfolioCollector, BankPtpDetails, BankPtpPage, BankPtpSummary, BankVisitCaseLookup, BankVisitDetails, BankVisitPage, BankVisitSummary, CaseDistributionPage, CaseDistributionSummary, DistributionCollector, DistributionImport, DistributionPreview, DistributionResult } from '../types/collections';
import { classificationFromPathname, classificationQuery } from '../organizationClassification';
import type { CollectionScoreSource, SaveCollectionScoreSource } from '../types/score';
import type { CollectionScoreOrganization, CollectionScoreAudit, CollectionScoreBucket, CollectionScoreDashboard, CollectionScorePeriods, CollectionScorePortfolio, SaveCollectionScoreBucket } from '../types/score';

function params(values: Record<string, unknown>) {
  const query = new URLSearchParams();
  Object.entries(values).forEach(([key, value]) => { if (value !== undefined && value !== null && value !== '') query.set(key, String(value)); });
  return query;
}

function allPages<TPage extends { items: unknown[] }>(load: (page: number, pageSize: number) => Promise<TPage>, pageSize = 100) {
  return loadAllPages(load, pageSize);
}

// Bank workspace screens are organization-scoped. Reuse their API calls for the
// sibling installment-company route while keeping strict server-side type routes.
// When the URL carries ACT/WO/CORP context, append classification query params so
// portfolio/case modules stay isolated server-side.
apiClient.interceptors.request.use(config => {
  const path = window.location.pathname;
  if (path.startsWith('/installment-companies/') && config.url?.startsWith('/banks/'))
    config.url = config.url.replace('/banks/', '/installment-companies/');

  const classification = classificationFromPathname(path);
  if (classification && config.url && (config.url.startsWith('/banks/') || config.url.startsWith('/installment-companies/'))) {
    const query = classificationQuery(classification);
    config.params = { ...query, ...(config.params as Record<string, unknown> | undefined) };
  }
  return config;
});

export const collectionsService = {
  async scoreSource(organizationId: string, portfolioType: string, portfolioId: string, reportingPeriod: string) { return (await apiClient.get<CollectionScoreSource>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}/source`, { params: { reportingPeriod } })).data; },
  async saveScoreSource(organizationId: string, portfolioType: string, portfolioId: string, value: SaveCollectionScoreSource) { await apiClient.put(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}/source`, value); },
  async scoreOrganizations() { return (await apiClient.get<CollectionScoreOrganization[]>(`/collections/score/organizations`)).data; },
  async scoreAllPortfolios(organizationId: string) { return (await apiClient.get<CollectionScorePortfolio[]>(`/collections/score/organizations/${organizationId}/portfolios`)).data; },
  async scorePortfolios(organizationId: string, portfolioType: string) { return (await apiClient.get<CollectionScorePortfolio[]>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios`)).data; },
  async ensureScoreSubdivision(organizationId: string, portfolioType: string, subClassification: string) { return (await apiClient.post<CollectionScorePortfolio>(`/collections/score/organizations/${organizationId}/${portfolioType}/subdivisions/${subClassification}`)).data; },
  async scoreDashboard(organizationId: string, portfolioType: string, portfolioId: string, reportingPeriod?: string) { return (await apiClient.get<CollectionScoreDashboard>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}`, { params: { reportingPeriod } })).data; },
  async scorePeriods(organizationId: string, portfolioType: string, portfolioId: string) { return (await apiClient.get<CollectionScorePeriods>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}/periods`)).data; },
  async scoreSummary(organizationId: string, portfolioType: string, portfolioId: string, reportingPeriod?: string) { return (await apiClient.get<CollectionScoreDashboard['summary']>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}/summary`, { params: { reportingPeriod } })).data; },
  async scoreHistory(organizationId: string, portfolioType: string, portfolioId: string, reportingPeriod: string, bucket?: string, page = 1, pageSize = 50) { return (await apiClient.get<CollectionScoreAudit[]>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}/history`, { params: { reportingPeriod, bucket, page, pageSize } })).data; },
  async saveScoreBucket(organizationId: string, portfolioType: string, portfolioId: string, bucket: string, value: SaveCollectionScoreBucket) { return (await apiClient.put<CollectionScoreBucket>(`/collections/score/organizations/${organizationId}/${portfolioType}/portfolios/${portfolioId}/${bucket}`, value)).data; },
  async assignmentOrganizations() { return (await apiClient.get<import('../types/collections').AssignmentOrganization[]>('/collections/assignments/organizations')).data; },
  async banks(search?: string) { return (await apiClient.get<BankDirectoryItem[]>('/banks', { params: { search } })).data; },
  async bank(id: string) { return (await apiClient.get<BankDirectoryItem>(`/banks/${id}`)).data; },
  async installmentCompanies(search?: string) { return (await apiClient.get<BankDirectoryItem[]>('/installment-companies', { params: { search } })).data; },
  async installmentCompany(id: string) { return (await apiClient.get<BankDirectoryItem>(`/installment-companies/${id}`)).data; },
  async bankPortfolioImports(bankId: string, values: { page?: number; pageSize?: number; search?: string } = {}) { return (await apiClient.get<BankPortfolioImportPage>(`/banks/${bankId}/portfolio-imports`, { params: values })).data; },
  async uploadBankPortfolio(bankId: string, file: File) { const form = new FormData(); form.append('file', file); return requestFormData<BankPortfolioImport>(`/banks/${bankId}/portfolio-imports`, form); },
  async previewBankPortfolioData(bankId: string, importId: string) { return (await apiClient.post<BankPortfolioImportDataPreview>(`/banks/${bankId}/portfolio-imports/${importId}/preview-data`)).data; },
  async confirmBankPortfolio(bankId: string, importId: string, notes?: string) { return (await apiClient.post<BankPortfolioImportConfirmResult>(`/banks/${bankId}/portfolio-imports/${importId}/confirm`, { notes: notes || null })).data; },
  async updateBankPortfolio(bankId: string, importId: string, notes?: string) { return (await apiClient.patch<BankPortfolioImport>(`/banks/${bankId}/portfolio-imports/${importId}`, { notes: notes || null })).data; },
  async previewBankPortfolioReplacement(bankId: string, importId: string, file: File) { const form = new FormData(); form.append('file', file); return requestFormData<BankPortfolioReplacementPreview>(`/banks/${bankId}/portfolio-imports/${importId}/replacement`, form); },
  async confirmBankPortfolioReplacement(bankId: string, importId: string, token: string) { return (await apiClient.post<BankPortfolioImport>(`/banks/${bankId}/portfolio-imports/${importId}/replacement/confirm`, { token })).data; },
  async deleteBankPortfolio(bankId: string, importId: string) { await apiClient.delete(`/banks/${bankId}/portfolio-imports/${importId}`); },
  async bankPortfolioCases(bankId: string, values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<BankPortfolioCasePage>(`/banks/${bankId}/portfolio-cases`, { params: { ...withoutPaging(values), page, pageSize } }).then(r => r.data)); },
  async bankPortfolioCase(bankId: string, caseId: string) { return (await apiClient.get<BankPortfolioCaseDetails>(`/banks/${bankId}/portfolio-cases/${caseId}`)).data; },
  async updateBankPortfolioCase(bankId: string, caseId: string, value: { mobile?: string; alternativeMobile?: string; address?: string; status: string; nextFollowUpAt?: string }) { return (await apiClient.patch<BankPortfolioCaseDetails>(`/banks/${bankId}/portfolio-cases/${caseId}`, value)).data; },
  async bankPortfolioCollectors(bankId: string) { return (await apiClient.get<BankPortfolioCollector[]>(`/banks/${bankId}/portfolio-cases/collectors`)).data; },
  async previewBankPortfolioAssignment(bankId: string, value: { caseIds: string[]; collectorId: string; reason: string }) { return (await apiClient.post<BankPortfolioAssignmentPreview>(`/banks/${bankId}/portfolio-cases/assignment/preview`, value)).data; },
  async assignBankPortfolioCases(bankId: string, value: { caseIds: string[]; collectorId: string; reason: string }) { return (await apiClient.post<BankPortfolioAssignmentPreview>(`/banks/${bankId}/portfolio-cases/assignment`, value)).data; },
  async exportBankPortfolioCases(bankId: string, values: Record<string, unknown> = {}) { return downloadApiFile(`/banks/${bankId}/portfolio-cases/export.csv?${params(values)}`, `portfolio-${bankId}.csv`); },
  async bankCustomers(bankId: string, values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<BankCustomerPage>(`/banks/${bankId}/customers`, { params: { ...withoutPaging(values), page, pageSize } }).then(r => r.data)); },
  async bankCustomer(bankId: string, customerId: string) { return (await apiClient.get<BankCustomerDetails>(`/banks/${bankId}/customers/${customerId}`)).data; },
  async bankCustomerImportPortfolios(bankId: string) { return (await apiClient.get<PortfolioLookup[]>(`/banks/${bankId}/customers/import/portfolios`)).data; },
  async uploadBankCustomerImport(bankId: string, file: File) { const form = new FormData(); form.append('file', file); return requestFormData<BankCustomerImportUpload>(`/banks/${bankId}/customers/import/upload`, form); },
  async previewBankCustomerImport(bankId: string, id: string, mapping: BankCustomerImportMapping) { return (await apiClient.post<BankCustomerImportPreview>(`/banks/${bankId}/customers/import/${id}/preview`, mapping)).data; },
  async confirmBankCustomerImport(bankId: string, id: string, previewId: string, excludedRows?: number[]) { return (await apiClient.post<BankCustomerImportResult>(`/banks/${bankId}/customers/import/${id}/confirm`, { previewId, excludedRows })).data; },
  async distributionSummary(bankId: string) { return (await apiClient.get<CaseDistributionSummary>(`/banks/${bankId}/distribution/summary`)).data; },
  async distributionCases(bankId: string, assigned: boolean, values: Record<string, unknown> = {}) {
    const { allMatching, ...query } = values;
    const load = (page: number, pageSize: number) => apiClient.get<CaseDistributionPage>(`/banks/${bankId}/distribution/${assigned ? 'assigned' : 'unassigned'}`, { params: { ...query, page, pageSize } }).then(r => r.data);
    if (!allMatching) return load(Number(query.page ?? 1), Number(query.pageSize ?? 20));
    const first = await load(1, 100);
    const rest = await Promise.all(Array.from({ length: Math.min(Math.max(first.totalPages - 1, 0), 4) }, (_, index) => load(index + 2, 100)));
    return { ...first, items: [...first.items, ...rest.flatMap(page => page.items)] };
  },
  async distributionCollectors(bankId: string) { return (await apiClient.get<DistributionCollector[]>(`/banks/${bankId}/distribution/collectors`)).data; },
  async distributionImports(bankId: string) { return (await apiClient.get<DistributionImport[]>(`/banks/${bankId}/distribution/imports`)).data; },
  async previewDistribution(bankId: string, action: 'assign' | 'reassign' | 'unassign', value: { caseIds: string[]; collectorId?: string; reason: string }) { return (await apiClient.post<DistributionPreview>(`/banks/${bankId}/distribution/${action}/preview`, value)).data; },
  async applyDistribution(bankId: string, action: 'assign' | 'reassign' | 'unassign', value: { caseIds: string[]; collectorId?: string; reason: string }) { return (await apiClient.post<DistributionResult>(`/banks/${bankId}/distribution/${action}`, value)).data; },
  async previewAutoDistribution(bankId: string, value: { caseIds: string[]; collectorIds: string[]; method: string; reason: string }) { return (await apiClient.post<AutoDistributionPreview>(`/banks/${bankId}/distribution/auto/preview`, value)).data; },
  async confirmAutoDistribution(bankId: string, value: { caseIds: string[]; collectorIds: string[]; method: string; reason: string }) { return (await apiClient.post<DistributionResult>(`/banks/${bankId}/distribution/auto/confirm`, value)).data; },
  async uploadDistributionImport(bankId: string, file: File) { const form = new FormData(); form.append('file', file); return requestFormData<BankDistributionImportUpload>(`/banks/${bankId}/distribution/import/upload`, form); },
  async previewDistributionImport(bankId: string, id: string, mapping: BankDistributionImportMapping) { return (await apiClient.post<BankDistributionImportPreview>(`/banks/${bankId}/distribution/import/${id}/preview`, mapping)).data; },
  async confirmDistributionImport(bankId: string, id: string, previewId: string, reassignExisting = false, excludedRows?: number[]) { return (await apiClient.post<BankDistributionImportResult>(`/banks/${bankId}/distribution/import/${id}/confirm`, { previewId, reassignExisting, excludedRows })).data; },
  async distributionImportCollectors(bankId: string) { return (await apiClient.get<DistributionCollector[]>(`/banks/${bankId}/distribution/import/collectors`)).data; },
  async bankActivities(bankId: string, values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<BankActivityPage>(`/banks/${bankId}/activities`, { params: { ...withoutPaging(values), page, pageSize } }).then(r => r.data)); },
  async bankActivitySummary(bankId: string) { return (await apiClient.get<BankActivitySummary>(`/banks/${bankId}/activities/summary`)).data; },
  async bankActivity(bankId: string, activityId: string) { return (await apiClient.get<BankActivityDetails>(`/banks/${bankId}/activities/${activityId}`)).data; },
  async bankCaseActivityTimeline(bankId: string, caseId: string) { return (await apiClient.get<BankActivityItem[]>(`/banks/${bankId}/activities/case/${caseId}`)).data; },
  async bankActivityCases(bankId: string, search?: string) { return (await apiClient.get<BankActivityCaseLookup[]>(`/banks/${bankId}/activities/cases`, { params: { search } })).data; },
  async bankActivityCollectors(bankId: string) { return (await apiClient.get<BankPortfolioCollector[]>(`/banks/${bankId}/activities/collectors`)).data; },
  async createBankActivity(bankId: string, value: { caseId: string; activityType: string; outcome?: string; notes?: string; nextFollowUpAt?: string }) { return (await apiClient.post<BankActivityDetails>(`/banks/${bankId}/activities`, value)).data; },
  async bankPtps(bankId:string,values:Record<string,unknown>={}){return allPages((page,pageSize)=>apiClient.get<BankPtpPage>(`/banks/${bankId}/ptps`,{params:{...withoutPaging(values),page,pageSize}}).then(r=>r.data));},
  async bankPtpSummary(bankId:string){return(await apiClient.get<BankPtpSummary>(`/banks/${bankId}/ptps/summary`)).data;},
  async bankPtp(bankId:string,ptpId:string){return(await apiClient.get<BankPtpDetails>(`/banks/${bankId}/ptps/${ptpId}`)).data;},
  async bankPtpCases(bankId:string,search?:string){return(await apiClient.get<BankActivityCaseLookup[]>(`/banks/${bankId}/ptps/cases`,{params:{search}})).data;},
  async bankPtpCollectors(bankId:string){return(await apiClient.get<BankPortfolioCollector[]>(`/banks/${bankId}/ptps/collectors`)).data;},
  async createBankPtp(bankId:string,value:{caseId:string;promiseAmount:number;promiseDate:string;notes?:string}){return(await apiClient.post<BankPtpDetails>(`/banks/${bankId}/ptps`,value)).data;},
  async changeBankPtpStatus(bankId:string,ptpId:string,status:string){return(await apiClient.post<BankPtpDetails>(`/banks/${bankId}/ptps/${ptpId}/status`,{status})).data;},
  async bankVisits(bankId:string,values:Record<string,unknown>={}){return allPages((page,pageSize)=>apiClient.get<BankVisitPage>(`/banks/${bankId}/visits`,{params:{...withoutPaging(values),page,pageSize}}).then(r=>r.data));},
  async bankVisitSummary(bankId:string){return(await apiClient.get<BankVisitSummary>(`/banks/${bankId}/visits/summary`)).data;},
  async bankVisit(bankId:string,visitId:string){return(await apiClient.get<BankVisitDetails>(`/banks/${bankId}/visits/${visitId}`)).data;},
  async bankVisitCases(bankId:string,search?:string){return(await apiClient.get<BankVisitCaseLookup[]>(`/banks/${bankId}/visits/cases`,{params:{search}})).data;},
  async bankVisitCollectors(bankId:string){return(await apiClient.get<BankPortfolioCollector[]>(`/banks/${bankId}/visits/collectors`)).data;},
  async createBankVisit(bankId:string,value:{caseId:string;assignedCollectorId?:string;scheduledAt:string;address?:string;purpose?:string;notes?:string}){return(await apiClient.post<BankVisitDetails>(`/banks/${bankId}/visits`,value)).data;},
  async completeBankVisit(bankId:string,visitId:string,value:{result:string;notes?:string;nextFollowUpAt?:string}){return(await apiClient.post<BankVisitDetails>(`/banks/${bankId}/visits/${visitId}/complete`,value)).data;},
  async rescheduleBankVisit(bankId:string,visitId:string,scheduledAt:string){return(await apiClient.post<BankVisitDetails>(`/banks/${bankId}/visits/${visitId}/reschedule`,{scheduledAt})).data;},
  async reassignBankVisit(bankId:string,visitId:string,collectorId:string){return(await apiClient.post<BankVisitDetails>(`/banks/${bankId}/visits/${visitId}/reassign`,{collectorId})).data;},
  async cancelBankVisit(bankId:string,visitId:string,notes?:string){return(await apiClient.post<BankVisitDetails>(`/banks/${bankId}/visits/${visitId}/cancel`,{notes})).data;},
  async changeBankVisitStatus(bankId:string,visitId:string,status:string,notes?:string){return(await apiClient.post<BankVisitDetails>(`/banks/${bankId}/visits/${visitId}/status`,{status,notes})).data;},
  async bankDcr(bankId:string,values:Record<string,unknown>={}){return allPages((page,pageSize)=>apiClient.get<BankDcrPage>(`/banks/${bankId}/dcr`,{params:{...withoutPaging(values),page,pageSize}}).then(r=>r.data));},
  async bankDcrDetails(bankId:string,id:string){return(await apiClient.get<BankDcrItem>(`/banks/${bankId}/dcr/${id}`)).data;},
  async bankDcrCases(bankId:string,search?:string){return(await apiClient.get<BankActivityCaseLookup[]>(`/banks/${bankId}/dcr/cases`,{params:{search}})).data;},
  async createBankDcr(bankId:string,value:Record<string,unknown>){return(await apiClient.post<BankDcrItem>(`/banks/${bankId}/dcr`,value)).data;},
  async bankDcrCollectors(bankId:string){return(await apiClient.get<BankDcrCollector[]>(`/banks/${bankId}/dcr/collectors`)).data;},
  async bankComplaints(bankId:string,values:Record<string,unknown>={}){return allPages((page,pageSize)=>apiClient.get<BankComplaintPage>(`/banks/${bankId}/complaints`,{params:{...withoutPaging(values),page,pageSize}}).then(r=>r.data));},
  async bankComplaintSummary(bankId:string){return(await apiClient.get<BankComplaintSummary>(`/banks/${bankId}/complaints/summary`)).data;},
  async bankComplaint(bankId:string,id:string){return(await apiClient.get<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}`)).data;},
  async bankComplaintCases(bankId:string,search?:string){return(await apiClient.get<BankComplaintCase[]>(`/banks/${bankId}/complaints/cases`,{params:{search}})).data;},
  async bankComplaintEmployees(bankId:string){return(await apiClient.get<BankComplaintEmployee[]>(`/banks/${bankId}/complaints/employees`)).data;},
  async createBankComplaint(bankId:string,value:{caseId:string;type:string;priority:string;description:string;dueAt?:string;assignedToId?:string;note?:string}){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints`,value)).data;},
  async assignBankComplaint(bankId:string,id:string,assignedToId:string,expectedUpdatedAt:string,reason?:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/assign`,{assignedToId,reason,expectedUpdatedAt})).data;},
  async prioritizeBankComplaint(bankId:string,id:string,priority:string,expectedUpdatedAt:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/priority`,{priority,expectedUpdatedAt})).data;},
  async startBankComplaint(bankId:string,id:string,expectedUpdatedAt:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/start`,{expectedUpdatedAt})).data;},
  async noteBankComplaint(bankId:string,id:string,text:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/notes`,{text})).data;},
  async resolveBankComplaint(bankId:string,id:string,resolution:string,expectedUpdatedAt:string,notes?:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/resolve`,{resolution,notes,expectedUpdatedAt})).data;},
  async closeBankComplaint(bankId:string,id:string,expectedUpdatedAt:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/close`,{expectedUpdatedAt})).data;},
  async reopenBankComplaint(bankId:string,id:string,reason:string,expectedUpdatedAt:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/reopen`,{reason,expectedUpdatedAt})).data;},
  async rejectBankComplaint(bankId:string,id:string,reason:string,expectedUpdatedAt:string){return(await apiClient.post<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/reject`,{reason,expectedUpdatedAt})).data;},
  async uploadBankComplaintAttachment(bankId:string,id:string,file:File){const form=new FormData();form.append('file',file);return requestFormData<BankComplaintDetails>(`/banks/${bankId}/complaints/${id}/attachments`,form);},
  async downloadBankComplaintAttachment(bankId:string,id:string,attachmentId:string,fileName:string){return downloadApiFile(`/banks/${bankId}/complaints/${id}/attachments/${attachmentId}`,fileName);},
  async removeBankComplaintAttachment(bankId:string,id:string,attachmentId:string){await apiClient.delete(`/banks/${bankId}/complaints/${id}/attachments/${attachmentId}`);},
  async archiveSummary(bankId:string){return(await apiClient.get<ArchiveSummary>(`/banks/${bankId}/archive/summary`)).data;},
  async archivedCases(bankId:string,values:Record<string,unknown>={}){return allPages((page,pageSize)=>apiClient.get<ArchiveCasePage>(`/banks/${bankId}/archive/cases`,{params:{...withoutPaging(values),page,pageSize}}).then(r=>r.data));},
  async archivedCase(bankId:string,id:string){return(await apiClient.get<ArchiveCaseDetails>(`/banks/${bankId}/archive/cases/${id}`)).data;},
  async archiveCase(bankId:string,id:string,reason:string,notes?:string,expectedUpdatedAt?:string){await apiClient.post(`/banks/${bankId}/cases/${id}/archive`,{reason,notes,expectedUpdatedAt});},
  async restoreCase(bankId:string,id:string,reason:string,expectedUpdatedAt?:string){await apiClient.post(`/banks/${bankId}/cases/${id}/restore`,{reason,expectedUpdatedAt});},
  async archivedPortfolios(bankId:string,values:Record<string,unknown>={}){return allPages((page,pageSize)=>apiClient.get<ArchivePortfolioPage>(`/banks/${bankId}/archive/portfolios`,{params:{...withoutPaging(values),page,pageSize}}).then(r=>r.data));},
  async archivePortfolio(bankId:string,id:string,reason:string,notes?:string){await apiClient.post(`/banks/${bankId}/portfolio-imports/${id}/archive`,{reason,notes});},
  async restorePortfolio(bankId:string,id:string,reason:string){await apiClient.post(`/banks/${bankId}/portfolio-imports/${id}/restore`,{reason});},
  async dashboard(organizationId?: string) { return (await apiClient.get<CollectionDashboard>('/collections/dashboard', { params: { organizationId } })).data; },
  async creditorDashboard() { return (await apiClient.get<CollectionCreditorDashboard>('/collections/dashboard/creditors')).data; },
  async collectorDashboard() { return (await apiClient.get<CollectionCollectorDashboard>('/collections/dashboard/collectors')).data; },
  async clients(values: { page?: number; pageSize?: number; search?: string; type?: string; active?: boolean } = {}) { return allPages((page, pageSize) => apiClient.get<PagedResult<ClientCard>>('/collections/clients', { params: { ...withoutPaging(values), page, pageSize } }).then(r => r.data)); },
  async listCases(values: CaseFilters = {}) { return (await apiClient.get<PagedResult<CollectionCase>>(`/collections/cases?${params(values as Record<string, unknown>)}`)).data; },
  async caseCollectors() { return (await apiClient.get<CollectorLookup[]>('/collections/cases/collectors')).data; },
  async cases(values: CaseFilters = {}) { return allPages((page, pageSize) => apiClient.get<PagedResult<CollectionCase>>(`/collections/cases?${params({ ...withoutPaging(values as Record<string, unknown>), page, pageSize })}`).then(r => r.data)); },
  async caseDetails(id: string) { return (await apiClient.get<CaseDetails>(`/collections/cases/${id}`)).data; },
  async lookupNationalId(nationalId: string) { return (await apiClient.get<NationalIdLookup>(`/collections/national-id/${encodeURIComponent(nationalId)}`)).data; },
  async revealSensitive(id: string) { return (await apiClient.post<CaseDetails>(`/collections/cases/${id}/reveal-sensitive`)).data; },
  async archiveCollectionCase(id: string, reason: string, notes?: string) { await apiClient.post(`/collections/cases/${id}/archive`, { reason, notes }); },
  async restoreCollectionCase(id: string, reason: string) { await apiClient.post(`/collections/cases/${id}/restore`, { reason }); },
  async myWork() { return (await apiClient.get<WorkQueue>('/collections/work-queue/my')).data; },
  async createActivity(id: string, value: { activityType: string; result?: string; notes?: string; channel?: string; nextFollowUpAt?: string }) { return (await apiClient.post<Activity>(`/collections/cases/${id}/activities`, value)).data; },
  async createPromise(id: string, value: { promisedAmount: number; promiseDate: string; channel: string; notes?: string }) { return (await apiClient.post<PromiseItem>(`/collections/cases/${id}/promises`, value)).data; },
  async updateActivity(caseId: string, activityId: string, value: { activityType: string; result?: string; notes?: string; channel?: string; nextFollowUpAt?: string }) { return (await apiClient.put<Activity>(`/collections/cases/${caseId}/activities/${activityId}`, value)).data; },
  async deleteActivity(caseId: string, activityId: string) { await apiClient.delete(`/collections/cases/${caseId}/activities/${activityId}`); },
  async updatePromise(id: string, value: { promisedAmount: number; promiseDate: string; channel: string; notes?: string }) { return (await apiClient.put<PromiseItem>(`/collections/promises/${id}`, value)).data; },
  async deletePromise(id: string) { await apiClient.delete(`/collections/promises/${id}`); },
  async submitPayment(id: string, value: { amount: number; paymentDate: string; method: string; referenceNumber: string; currencyCode?: string }) { return (await apiClient.post<PaymentItem>(`/collections/cases/${id}/payments`, value)).data; },
  async promises(values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<PagedResult<PromiseItem>>(`/collections/promises?${params({ ...withoutPaging(values), page, pageSize })}`).then(r => r.data)); },
  async changePromiseStatus(id: string, status: string) { return (await apiClient.patch<PromiseItem>(`/collections/promises/${id}/status`, { status })).data; },
  async payments(values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<PagedResult<PaymentItem>>(`/collections/payments?${params({ ...withoutPaging(values), page, pageSize })}`).then(r => r.data)); },
  async paymentSummary() { return (await apiClient.get<PaymentSummary>('/collections/payments/summary')).data; },
  async paymentFilterOptions() { return (await apiClient.get<PaymentFilterOptions>('/collections/payments/filter-options')).data; },
  async payment(id: string) { return (await apiClient.get<PaymentDetails>(`/collections/payments/${id}`)).data; },
  async reviewPayment(id: string, approve: boolean, rejectionReason?: string) { return (await apiClient.patch<PaymentItem>(`/collections/payments/${id}/review`, { approve, rejectionReason })).data; },
  async previewAssignment(value: { caseIds: string[]; collectorId: string; teamId?: string; reason: string; confirmed: boolean }) { return (await apiClient.post<AssignmentPreview>('/collections/assignments/preview', value)).data; },
  async assign(value: { caseIds: string[]; collectorId: string; teamId?: string; reason: string; confirmed: boolean }) { return (await apiClient.post<AssignmentPreview>('/collections/assignments', value)).data; },
  async previewImportedCollectorLinks(organizationId?: string) { return (await apiClient.get<ImportedCollectorLinkResult>('/collections/assignments/imported-collectors', { params: { organizationId } })).data; },
  async applyImportedCollectorLinks(organizationId?: string) { return (await apiClient.post<ImportedCollectorLinkResult>('/collections/assignments/imported-collectors', {}, { params: { organizationId } })).data; },
  async previewAutomaticAssignment(value: { caseIds: string[]; collectorIds?: string[]; teamId?: string; maxActiveCases: number; confirmed: boolean }) { return (await apiClient.post<AutoAssignmentPreview>('/collections/assignments/automatic/preview', value)).data; },
  async applyAutomaticAssignment(value: { caseIds: string[]; collectorIds?: string[]; teamId?: string; maxActiveCases: number; confirmed: boolean }) { return (await apiClient.post<AutoAssignmentPreview>('/collections/assignments/automatic', value)).data; },
  async previewUnassignment(value: { caseIds: string[]; reason: string; confirmed: boolean }) { return (await apiClient.post<AssignmentPreview>('/collections/assignments/unassign/preview', value)).data; },
  async unassign(value: { caseIds: string[]; reason: string; confirmed: boolean }) { return (await apiClient.post<AssignmentPreview>('/collections/assignments/unassign', value)).data; },
  async collectors() { return (await apiClient.get<CollectorLookup[]>('/collections/assignments/collectors')).data; },
  async visits(values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<PagedResult<FieldVisit>>(`/collections/visits?${params({ ...withoutPaging(values), page, pageSize })}`).then(r => r.data)); },
  async visitSummary() { return (await apiClient.get<FieldVisitSummary>('/collections/visits/summary')).data; },
  async visitFilterOptions() { return (await apiClient.get<FieldVisitFilterOptions>('/collections/visits/filter-options')).data; },
  async visitScheduleOptions(search?: string) { return (await apiClient.get<FieldVisitScheduleOptions>('/collections/visits/schedule-options', { params: { search } })).data; },
  async visit(id: string) { return (await apiClient.get<FieldVisitDetails>(`/collections/visits/${id}`)).data; },
  async createVisit(value: { caseId: string; collectorId: string; scheduledAt: string; address: string; governorate?: string; area?: string; notes?: string }) { return (await apiClient.post<FieldVisit>('/collections/visits', value)).data; },
  async completeVisit(id: string, result: string, notes?: string) { return (await apiClient.patch<FieldVisit>(`/collections/visits/${id}/complete`, { result, notes })).data; },
  async complaints(values: Record<string, unknown> = {}) { return allPages((page, pageSize) => apiClient.get<PagedResult<Complaint>>(`/collections/complaints?${params({ ...withoutPaging(values), page, pageSize })}`).then(r => r.data)); },
  async createComplaint(value: { caseId: string; reference: string; source: string; category: string; severity: string; description: string; receivedAt: string; slaDueAt: string; ownerId: string }) { return (await apiClient.post<Complaint>('/collections/complaints', value)).data; },
  async changeComplaintStatus(id: string, status: string, resolution?: string) { return (await apiClient.patch<Complaint>(`/collections/complaints/${id}/status`, { status, resolution })).data; },
  async audit(values: Record<string, unknown> = {}) { return (await apiClient.get<PagedResult<CollectionAudit>>(`/collections/audit?${params(values)}`)).data; },
  async portfolios(organizationId?: string) { return (await apiClient.get<PortfolioLookup[]>('/collections/imports/portfolios', { params: { organizationId } })).data; },
  async imports(values: Record<string, unknown> = {}) { return (await apiClient.get<PagedResult<ImportBatch>>(`/collections/imports?${params(values)}`)).data; },
  async uploadImport(organizationId: string, portfolioId: string, file: File) { const form = new FormData(); form.append('organizationId', organizationId); form.append('portfolioId', portfolioId); form.append('file', file); return requestFormData<ImportBatch>('/collections/imports', form); },
  async importPreview(id: string, values: Record<string, unknown> = {}) { return (await apiClient.get<ImportPreview>(`/collections/imports/${id}?${params(values)}`)).data; },
  async confirmImport(id: string, notes?: string, excludedRowNumbers?: number[]) { return (await apiClient.post<ImportBatch>(`/collections/imports/${id}/confirm`, { notes, excludedRowNumbers })).data; },
  async downloadImportErrors(id: string) { return downloadApiFile(`/collections/imports/${id}/errors.csv`, `collection-import-${id}-errors.csv`); },
  async deleteImport(id: string) { await apiClient.delete(`/collections/imports/${id}`); },
  async configuration() { return (await apiClient.get<CollectionsConfiguration>('/collections/configuration')).data; },
  async saveClient(id: string | undefined, value: SaveClientConfiguration) { return (await apiClient.request<ClientConfiguration>({ method: id ? 'put' : 'post', url: id ? `/collections/configuration/clients/${id}` : '/collections/configuration/clients', data: value })).data; },
  async uploadClientLogo(id: string, file: File) { const form = new FormData(); form.append('file', file); return requestFormData<{ logoUrl: string }>(`/collections/branding/clients/${id}/logo`, form); },
  async savePortfolio(id: string | undefined, value: SavePortfolioConfiguration) { return (await apiClient.request<PortfolioConfiguration>({ method: id ? 'put' : 'post', url: id ? `/collections/configuration/portfolios/${id}` : '/collections/configuration/portfolios', data: value })).data; },
  async ensureDesk(organizationId: string, primaryClassification: string, subClassification: string) {
    return (await apiClient.post<PortfolioConfiguration>('/collections/configuration/desks', { organizationId, primaryClassification, subClassification })).data;
  },
  async saveBucket(id: string | undefined, value: SaveBucketConfiguration) { return (await apiClient.request<BucketConfiguration>({ method: id ? 'put' : 'post', url: id ? `/collections/configuration/buckets/${id}` : '/collections/configuration/buckets', data: value })).data; },
  async deleteClient(id: string) { await apiClient.delete(`/collections/configuration/clients/${id}`); },
  async deletePortfolio(id: string) { await apiClient.delete(`/collections/configuration/portfolios/${id}`); },
  async deleteBucket(id: string) { await apiClient.delete(`/collections/configuration/buckets/${id}`); },
  async attachments(caseId: string) { return (await apiClient.get<CollectionAttachment[]>(`/collections/attachments/case/${caseId}`)).data; },
  async uploadAttachment(caseId: string, category: string, file: File, paymentId?: string) { const form = new FormData(); form.append('caseId', caseId); form.append('category', category); if (paymentId) form.append('paymentId', paymentId); form.append('file', file); return requestFormData<CollectionAttachment>('/collections/attachments', form); },
  async downloadAttachment(id: string, fileName: string) { return downloadApiFile(`/collections/attachments/${id}/download`, fileName); },
  async deleteAttachment(id: string) { await apiClient.delete(`/collections/attachments/${id}`); },
  async executiveReport(values: Record<string, unknown>) { return (await apiClient.get<CollectionReport>(`/collections/reports/executive?${params(values)}`)).data; },
  async exportExecutiveReport(values: Record<string, unknown>) { return downloadApiFile(`/collections/reports/executive.csv?${params(values)}`, 'collections-executive.csv'); },
};
