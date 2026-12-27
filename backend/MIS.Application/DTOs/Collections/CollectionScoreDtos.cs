namespace MIS.Application.DTOs.Collections;

public sealed record CollectionScoreCellDto(
    string Category,
    int? CaseCount,
    decimal? ActualBalance,
    decimal? TargetPercent,
    decimal? TargetBalance,
    decimal? Missing,
    decimal? Percent,
    decimal? Weight,
    decimal? ActualVsTarget,
    decimal? Score);

public sealed record CollectionScoreBucketDto(
    string Code,
    string Version,
    IReadOnlyCollection<CollectionScoreCellDto> Categories,
    int? CaseCount = null,
    decimal? ActualBalance = null,
    decimal? TargetBalance = null,
    decimal? Weight = null,
    decimal? Score = null,
    IReadOnlyCollection<string>? Issues = null,
    int SystemCaseCount = 0,
    decimal? TotalPaid = null);

public sealed record CollectionScoreSummaryDto(decimal? TotalDueAmount, decimal? Paid, decimal? ScoreAll,
    int SystemCaseCount = 0, int PeriodCaseCount = 0, int UnclassifiedCaseCount = 0, decimal? UpperTableScore = null,
    int UnmappedSystemCaseCount = 0, decimal? TotalOutstanding = null);

public sealed record CollectionScoreDetailCellDto(
    string Category,
    decimal? ActualPercent,
    decimal? TargetPercent,
    decimal? AchievementRatio,
    decimal? Weight,
    decimal? Score);

public sealed record CollectionScoreDetailBucketDto(
    string Code,
    decimal? Balance,
    decimal? BalanceShare,
    decimal? Score,
    decimal? ReferenceScore,
    decimal? ReferenceDifference,
    IReadOnlyCollection<CollectionScoreDetailCellDto> Categories);

public sealed record CollectionScoreDueAnalysisDto(
    decimal? TotalDues,
    int? CaseCount,
    decimal? TargetPercent,
    decimal? TargetBalance,
    decimal? Paid,
    decimal? ActualPercent,
    decimal? AchievementRatio,
    decimal? Score,
    decimal? Weight);

public sealed record CollectionScoreWorkbookAnalysisDto(
    decimal? TotalOutstanding,
    decimal? TotalPaid,
    int? Bkt1To5CaseCount,
    int? NonForwardCaseCount,
    decimal? NonForwardShareWithinBkt1To5,
    int? TotalCaseCount,
    decimal? NonForwardShareOfTotalCases,
    decimal? BalanceScore,
    decimal? DueScore,
    decimal? ScoreAll,
    decimal? DetailedScore,
    decimal? BalanceWeight,
    decimal? BalanceContribution,
    decimal? DueWeight,
    decimal? DueContribution,
    decimal? DetailedFinalScore,
    decimal? ReferenceScore,
    decimal? ReferenceDifference,
    IReadOnlyCollection<CollectionScoreDetailBucketDto> DetailedBuckets,
    CollectionScoreDueAnalysisDto Due);

public sealed record CollectionScoreOrganizationDto(
    Guid Id,
    string Code,
    string NameArabic,
    string NameEnglish,
    string OrganizationType,
    string? LogoUrl);

public sealed record CollectionScorePortfolioDto(
    Guid Id,
    Guid OrganizationId,
    string Code,
    string NameArabic,
    string NameEnglish,
    string CurrencyCode,
    string? PrimaryClassification = null,
    string? SubClassification = null);

public sealed record CollectionScoreDashboardDto(
    CollectionScoreOrganizationDto Organization,
    string PortfolioType,
    CollectionScorePortfolioDto Portfolio,
    string ReportingPeriod,
    bool CanEdit,
    CollectionScoreSummaryDto Summary,
    IReadOnlyCollection<CollectionScoreBucketDto> Buckets,
    string CalculationStatus = "MANUAL",
    IReadOnlyCollection<string>? CalculationIssues = null,
    string? CalculationVersion = null,
    bool CanEditTargets = false,
    bool UsesReferenceDefaults = false,
    CollectionScoreWorkbookAnalysisDto? WorkbookAnalysis = null,
    FinancialTargetPortfolioDto? FinancialTarget = null);

public sealed record CollectionScorePeriodsDto(string CurrentPeriod, IReadOnlyCollection<string> Periods);

public sealed record CollectionScoreSourceImportDto(Guid Id, string FileName, int CaseCount);
public sealed record CollectionScoreSourceDto(string Version, IReadOnlyCollection<CollectionScoreSourceImportDto> Imports,
    Guid? OpeningImportId, string PaymentSource, IReadOnlyDictionary<string, string> Fields);
public sealed record SaveCollectionScoreSourceRequest(string ReportingPeriod, string ExpectedVersion, Guid OpeningImportId,
    bool CompleteOpeningPopulation, bool PaymentsReconciled, string PaymentSource, IReadOnlyDictionary<string, string> Fields);

public sealed record SaveCollectionScoreBucketRequest(
    string ReportingPeriod,
    string ExpectedVersion,
    IReadOnlyCollection<SaveCollectionScoreCellRequest> Categories);

public sealed record SaveCollectionScoreCellRequest(
    string Category,
    int? CaseCount,
    decimal? ActualBalance,
    decimal? TargetPercent,
    decimal? TargetBalance,
    decimal? Missing,
    decimal? Percent,
    decimal? Weight,
    decimal? ActualVsTarget,
    decimal? Score);

public sealed record CollectionScoreAuditDto(
    Guid Id,
    string PortfolioType,
    Guid? PortfolioId,
    string ReportingPeriod,
    string Bucket,
    string Category,
    string? BeforeJson,
    string AfterJson,
    string ModifiedBy,
    DateTimeOffset ModifiedAt);
