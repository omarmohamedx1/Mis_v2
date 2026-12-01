using MIS.Domain.Entities;

namespace MIS.Application.DTOs.Accounting;

public sealed record CommissionLineInput(string Bucket, decimal CollectionAmount, Guid[]? PaymentIds = null);
public sealed record CommissionAdvanceInput(Guid AdvanceId, decimal Amount);
public sealed record CommissionInput(Guid RequestId, Guid EmployeeId, Guid BankId, string Category, DateOnly Date,
    int Year, int Month, CommissionLineInput[] Lines, decimal Bonus = 0, decimal Deduction = 0,
    CommissionAdvanceInput[]? Advances = null, string? PreviewHash = null, int Revision = 0);
public sealed record CommissionLineSnapshot(string Bucket, decimal Company, decimal? FlatTarget,
    decimal CollectionAmount, decimal Rate, decimal Gross, Guid DistributionRuleId, int DistributionVersion,
    Guid BankRuleId, int BankVersion, Guid[] PaymentIds);
public sealed record CommissionPreview(Guid EmployeeId, string EmployeeName, string EmployeeCode, string JobTitle,
    Guid BankId, string BankName, string Category, DateOnly Date, int Year, int Month,
    CommissionLineSnapshot[] Lines, decimal Gross, decimal Bonus, decimal Advances, decimal Deduction,
    decimal TaxRate, decimal Tax, decimal Net, Guid TaxRuleId, int TaxVersion, string Hash);
public sealed record CommissionView(Guid Id, string Source, string Status, int Revision, CommissionPreview Calculation,
    CommissionAdvanceInput[] AdvanceUses, Guid? JournalId, DateOnly? PaidOn);
public sealed record CommissionFilter(DateOnly From, DateOnly To, string? Category = null, Guid? BankId = null,
    string? Search = null, string? Bucket = null, int? Year = null, int? Month = null, string? Status = null, int Page = 1, int PageSize = 30);
public sealed record CommissionTotals(decimal CollectionAmount, decimal Gross, decimal Bonus, decimal Advances, decimal Deduction, decimal Tax, decimal Net);
public sealed record CommissionCategoryTotal(string Category, decimal Amount, int Count);
public sealed record CommissionPage(CommissionView[] Items, int TotalCount, CommissionTotals Totals,
    decimal Approved, decimal Paid, decimal Unpaid, CommissionCategoryTotal[] Categories);
public sealed record CommissionAction(string Operation, int Revision, bool Confirmed, string? Reason = null, Guid? ExpenseAccountId = null);
public sealed record CommissionRuleInput(Guid? Id, int Version, string Kind, Guid? BankId, string Bucket,
    decimal Company, decimal Collector, decimal Supervisor, decimal Owner, decimal Manager,
    decimal? FlatTarget, decimal Tax, DateOnly From, DateOnly? To, bool Active);
public sealed record CommissionAdvanceView(Guid Id, string Employee, string Code, string Document,
    string? Classification, decimal Remaining, decimal Reserved);
public sealed record CommissionAutomaticRequest(int Year, int Month, string Category);
public sealed record CommissionAutomaticPreview(CommissionInput[] Inputs, CommissionPreview[] Previews, string[] Issues);
public sealed record CommissionImportRow(int Row, CommissionInput? Input, CommissionPreview? Preview, string[] Errors, bool Duplicate, decimal ImportedAdvanceAmount = 0);
public sealed record CommissionImportPreview(CommissionImportRow[] Rows, string FileHash);
public sealed record CommissionImportConfirm(CommissionInput[] Inputs, string[] ImportKeys);
public sealed record CommissionBankDistribution(Guid BankRuleId, DateOnly AsOf, string Status,
    Guid? DistributionRuleId, Guid? DistributionBankId, int? Version,
    decimal? Collector, decimal? Supervisor, decimal? Owner, decimal? Manager);
