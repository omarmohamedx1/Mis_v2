export interface CollectionScoreCell {
  category: string;
  caseCount: number | null;
  actualBalance: number | null;
  targetPercent: number | null;
  targetBalance: number | null;
  missing: number | null;
  percent: number | null;
  weight: number | null;
  actualVsTarget: number | null;
  score: number | null;
}

export interface CollectionScoreBucket {
  code: string;
  version: string;
  categories: CollectionScoreCell[];
  caseCount: number | null;
  actualBalance: number | null;
  targetBalance: number | null;
  weight: number | null;
  score: number | null;
  issues: string[];
  systemCaseCount: number;
  totalPaid: number | null;
}

export interface CollectionScoreDetailCell {
  category: string;
  actualPercent: number | null;
  targetPercent: number | null;
  achievementRatio: number | null;
  weight: number | null;
  score: number | null;
}

export interface CollectionScoreDetailBucket {
  code: string;
  balance: number | null;
  balanceShare: number | null;
  score: number | null;
  referenceScore: number | null;
  referenceDifference: number | null;
  categories: CollectionScoreDetailCell[];
}

export interface CollectionScoreDueAnalysis {
  totalDues: number | null;
  caseCount: number | null;
  targetPercent: number | null;
  targetBalance: number | null;
  paid: number | null;
  actualPercent: number | null;
  achievementRatio: number | null;
  score: number | null;
  weight: number | null;
}

export interface CollectionScoreWorkbookAnalysis {
  totalOutstanding: number | null;
  totalPaid: number | null;
  bkt1To5CaseCount: number | null;
  nonForwardCaseCount: number | null;
  nonForwardShareWithinBkt1To5: number | null;
  totalCaseCount: number | null;
  nonForwardShareOfTotalCases: number | null;
  balanceScore: number | null;
  dueScore: number | null;
  scoreAll: number | null;
  detailedScore: number | null;
  balanceWeight: number | null;
  balanceContribution: number | null;
  dueWeight: number | null;
  dueContribution: number | null;
  detailedFinalScore: number | null;
  referenceScore: number | null;
  referenceDifference: number | null;
  detailedBuckets: CollectionScoreDetailBucket[];
  due: CollectionScoreDueAnalysis;
}

export interface CollectionScoreOrganization {
  id: string;
  code: string;
  nameArabic: string;
  nameEnglish: string;
  organizationType: string;
  logoUrl?: string | null;
}

export interface CollectionScorePortfolio {
  id: string;
  organizationId: string;
  code: string;
  nameArabic: string;
  nameEnglish: string;
  currencyCode: string;
  primaryClassification?: string | null;
  subClassification?: string | null;
}

export interface CollectionScoreDashboard {
  calculationStatus?: 'MANUAL' | 'CALCULATED' | 'PARTIAL' | 'UNAVAILABLE';
  calculationIssues?: string[];
  calculationVersion?: string | null;
  organization: CollectionScoreOrganization;
  portfolioType: string;
  portfolio: CollectionScorePortfolio;
  reportingPeriod: string;
  canEdit: boolean;
  canEditTargets?: boolean;
  usesReferenceDefaults?: boolean;
  summary: {
    totalDueAmount: number | null;
    paid: number | null;
    scoreAll: number | null;
    systemCaseCount: number;
    periodCaseCount: number;
    unclassifiedCaseCount: number;
    upperTableScore: number | null;
    unmappedSystemCaseCount: number;
    totalOutstanding: number | null;
  };
  buckets: CollectionScoreBucket[];
  workbookAnalysis: CollectionScoreWorkbookAnalysis | null;
  financialTarget: import('./financialTargets').FinancialTargetPortfolio | null;
}

export interface CollectionScorePeriods {
  currentPeriod: string;
  periods: string[];
}

export interface CollectionScoreAudit {
  id: string;
  portfolioType: string;
  portfolioId: string | null;
  reportingPeriod: string;
  bucket: string;
  category: string;
  beforeJson: string | null;
  afterJson: string;
  modifiedBy: string;
  modifiedAt: string;
}

export type CollectionScoreField =
  | 'caseCount'
  | 'actualBalance'
  | 'targetPercent'
  | 'targetBalance'
  | 'missing'
  | 'percent'
  | 'weight'
  | 'actualVsTarget'
  | 'score';

export interface SaveCollectionScoreBucket {
  reportingPeriod: string;
  expectedVersion: string;
  categories: CollectionScoreCell[];
}

export interface CollectionScoreSource {
  version: string;
  imports: { id: string; fileName: string; caseCount: number }[];
  openingImportId: string | null;
  paymentSource: string;
  fields: Record<string, string>;
}

export interface SaveCollectionScoreSource {
  reportingPeriod: string;
  expectedVersion: string;
  openingImportId: string;
  completeOpeningPopulation: boolean;
  paymentsReconciled: boolean;
  paymentSource: string;
  fields: Record<string, string>;
}
