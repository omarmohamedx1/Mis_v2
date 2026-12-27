namespace MIS.Application.DTOs.Collections;

public sealed record FinancialTargetRateDto(string Segment, decimal? TargetPercent);
public sealed record SaveFinancialTargetRequest(Guid? ExpectedVersion, IReadOnlyList<FinancialTargetRateDto> Rates, string Reason);
public sealed record FinancialTargetActionRequest(Guid ExpectedVersion, string Reason);
public sealed record FinancialTargetSegmentDto(string Code, string NameEnglish, string NameArabic, decimal? Arrears,
    decimal? TargetPercent, decimal? TargetAmount, decimal? Achieved, decimal? Remaining, decimal? AchievementPercent);
public sealed record FinancialTargetPortfolioDto(Guid OrganizationId, string OrganizationNameArabic, string OrganizationNameEnglish,
    string OrganizationType, string? LogoUrl, Guid PortfolioId, string PortfolioCode, string PortfolioNameArabic,
    string PortfolioNameEnglish, string PortfolioType, string? Division, string CurrencyCode, string Status,
    Guid? Version, bool SourceAvailable, IReadOnlyList<string> Issues, decimal? Arrears, decimal? TargetAmount,
    decimal? Achieved, decimal? Remaining, decimal? AchievementPercent, IReadOnlyList<FinancialTargetSegmentDto> Segments);
public sealed record FinancialTargetAuditDto(Guid Id, string Action, string Status, Guid ActorId, DateTimeOffset OccurredAt,
    string Reason, string? BeforeJson, string AfterJson);
public sealed record FinancialTargetDetailDto(FinancialTargetPortfolioDto Portfolio, bool CanEdit, bool CanApprove,
    bool CanClose, IReadOnlyList<FinancialTargetAuditDto> History);
public sealed record FinancialTargetOrganizationDto(Guid Id, string NameArabic, string NameEnglish,
    string OrganizationType, string? LogoUrl, int PortfolioCount);
public sealed record FinancialTargetDashboardDto(string ReportingPeriod, int BankCount, int InstallmentCompanyCount,
    decimal? Arrears, decimal? TargetAmount, decimal? Achieved, decimal? Remaining, decimal? AchievementPercent,
    IReadOnlyList<FinancialTargetPortfolioDto> Portfolios, IReadOnlyList<FinancialTargetOrganizationDto> Organizations);
