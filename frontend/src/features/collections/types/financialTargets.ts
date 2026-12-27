export interface FinancialTargetSegment {
  code: string;
  nameEnglish: string;
  nameArabic: string;
  arrears: number | null;
  targetPercent: number | null;
  targetAmount: number | null;
  achieved: number | null;
  remaining: number | null;
  achievementPercent: number | null;
}

export interface FinancialTargetPortfolio {
  organizationId: string;
  organizationNameArabic: string;
  organizationNameEnglish: string;
  organizationType: string;
  logoUrl: string | null;
  portfolioId: string;
  portfolioCode: string;
  portfolioNameArabic: string;
  portfolioNameEnglish: string;
  portfolioType: string;
  division: string | null;
  currencyCode: string;
  status: string;
  version: string | null;
  sourceAvailable: boolean;
  issues: string[];
  arrears: number | null;
  targetAmount: number | null;
  achieved: number | null;
  remaining: number | null;
  achievementPercent: number | null;
  segments: FinancialTargetSegment[];
}

export interface FinancialTargetDashboard {
  reportingPeriod: string;
  bankCount: number;
  installmentCompanyCount: number;
  arrears: number | null;
  targetAmount: number | null;
  achieved: number | null;
  remaining: number | null;
  achievementPercent: number | null;
  portfolios: FinancialTargetPortfolio[];
  organizations: {
    id: string;
    nameArabic: string;
    nameEnglish: string;
    organizationType: string;
    logoUrl: string | null;
    portfolioCount: number;
  }[];
}

export interface FinancialTargetAudit {
  id: string;
  action: string;
  status: string;
  actorId: string;
  occurredAt: string;
  reason: string;
  beforeJson: string | null;
  afterJson: string;
}

export interface FinancialTargetDetail {
  portfolio: FinancialTargetPortfolio;
  canEdit: boolean;
  canApprove: boolean;
  canClose: boolean;
  history: FinancialTargetAudit[];
}
