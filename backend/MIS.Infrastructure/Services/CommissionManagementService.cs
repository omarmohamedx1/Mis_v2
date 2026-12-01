using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MIS.Application.Common;
using MIS.Application.DTOs.Accounting;
using MIS.Application.Interfaces;
using MIS.Domain.Accounting;
using MIS.Domain.Constants;
using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence;

namespace MIS.Infrastructure.Services;

public sealed partial class CommissionManagementService(ApplicationDbContext db, ICurrentUserContext user,
    IAccountingBookService book, IFinanceService finance) : ICommissionManagementService
{
    internal static readonly string[] Categories = ["COLLECTOR", "SUPERVISOR", "OWNER", "MANAGER"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private bool Admin => user.Roles.Contains("Admin") || user.Permissions.Contains("*");
    private void Access()
    {
        if (!Admin && !user.Permissions.Contains(SystemPermissionCodes.FinanceAccess) && !user.Permissions.Contains("accounting.access")) throw new HrForbiddenException("غير مسموح / Accounting access required.");
    }
    private void Manage()
    {
        Access(); if (!Admin && !user.Permissions.Contains(SystemPermissionCodes.AccountingCommissionManage)) throw new HrForbiddenException("صلاحية إدارة العمولات مطلوبة / Commission management permission required.");
    }
    private void Approve()
    {
        Access(); if (!Admin && !user.Permissions.Contains(SystemPermissionCodes.AccountingCommissionApprove)) throw new HrForbiddenException("صلاحية اعتماد العمولات مطلوبة / Commission approval permission required.");
    }
    private static void Require(bool valid, string ar, string en) { if (!valid) throw new HrValidationException(ar + " / " + en); }
    private static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, OperatingSystem.IsWindows() ? "Egypt Standard Time" : "Africa/Cairo").DateTime);
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, Json))));
    private void Audit(string action, Guid id, object? before, object? after, string? reason = null) => db.FinancialAuditLogs.Add(new(user.UserId, action, "CommissionManagement", id, JsonSerializer.Serialize(before, Json), JsonSerializer.Serialize(after, Json), reason, DateTimeOffset.UtcNow));
    private async Task Lock(CancellationToken ct)
    {
        if (db.Database.IsNpgsql()) await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(7243119801)", ct);
    }
    private static void Dates(DateOnly from, DateOnly? to) => Require(from.Year is >= 2000 and <= 2100 && (to == null || to >= from && to.Value.Year <= 2100), "فترة غير صحيحة", "Invalid date range");
    private static void Percent(decimal value) => Require(value is >= 0 and <= 100 && decimal.Round(value, 5) == value, "النسبة من صفر إلى 100 وبحد أقصى خمس منازل", "Percentage must be 0–100 with up to five decimal places");

    private async Task<CommissionRateVersion[]> EffectiveRules(DateOnly date, CancellationToken ct)
    {
        var versions = await db.CommissionRateVersions.AsNoTracking().Where(x => x.From <= date).ToListAsync(ct);
        return versions.GroupBy(x => x.FamilyId).Select(g => g.OrderByDescending(x => x.Version).First()).Where(x => x.Active && (x.To == null || x.To >= date)).ToArray();
    }

    public async Task<CommissionPreview> PreviewAsync(CommissionInput input, CancellationToken ct)
    {
        Access(); Dates(input.Date, input.Date);
        Require(Categories.Contains(input.Category) && input.Year is >= 2000 and <= 2100 && input.Month is >= 1 and <= 12, "الفئة أو شهر العمولة غير صحيح", "Invalid category or commission period");
        Require(input.Lines is { Length: > 0 and <= 100 }, "أدخل سطر تحصيل واحدًا على الأقل", "Provide 1–100 collection lines");
        var employee = await db.Employees.AsNoTracking().Include(x => x.Position).SingleOrDefaultAsync(x => x.Id == input.EmployeeId, ct) ?? throw new HrValidationException("الموظف غير موجود / Employee not found");
        var bank = await db.CollectionClientOrganizations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.BankId, ct) ?? throw new HrValidationException("البنك غير موجود / Bank not found");
        var rules = await EffectiveRules(input.Date, ct);
        CommissionRateVersion Resolve(string kind, Func<CommissionRateVersion, bool> match)
        {
            var matches = rules.Where(x => x.Kind == kind && match(x)).ToArray();
            var specific = matches.Where(x => x.BankId == input.BankId).ToArray();
            var selected = specific.Length > 0 ? specific : matches.Where(x => x.BankId == null).ToArray();
            Require(selected.Length == 1, "قاعدة عمولة ناقصة أو متعارضة؛ راجع الإعدادات", $"Missing or conflicting {kind} rule; configure the required rate, including 40% W.Off when applicable");
            return selected[0];
        }
        var taxRule = Resolve("TAX", _ => true);
        var lines = new List<CommissionLineSnapshot>(); var usedSources = new HashSet<Guid>();
        foreach (var line in input.Lines)
        {
            Require(!string.IsNullOrWhiteSpace(line.Bucket), "اختر BKT", "Bucket is required");
            var bucket = line.Bucket.Trim().ToUpperInvariant(); var bankRule = Resolve("BANK", x => x.Bucket == bucket);
            var distribution = Resolve("DISTRIBUTION", x => x.Company == bankRule.Company);
            var rate = input.Category switch { "COLLECTOR" => distribution.Collector, "SUPERVISOR" => distribution.Supervisor, "OWNER" => distribution.Owner, _ => distribution.Manager };
            var ids = line.PaymentIds ?? [];
            foreach (var id in ids) Require(usedSources.Add(id), "تكرار مصدر تحصيل داخل الحساب", "Duplicate collection source within calculation");
            if (ids.Length > 0)
            {
                var payments = await db.CollectionPayments.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.Status, x.Amount, x.PaymentDate, BankId = x.Case.Portfolio.OrganizationId }).ToArrayAsync(ct);
                Require(payments.Length == ids.Length && payments.All(x => x.Status == "APPROVED" && x.BankId == input.BankId && x.PaymentDate.Year == input.Year && x.PaymentDate.Month == input.Month) && payments.Sum(x => x.Amount) == line.CollectionAmount, "مصدر التحصيل غير معتمد أو لا يطابق البنك والفترة والمبلغ", "Source payments must be approved and match the bank, period and collection amount");
                await ValidateSourceAssignments(ids, input, bucket, ct);
            }
            CommissionCalculationResult calculated;
            try { calculated = CommissionCalculation.Preview([new(line.CollectionAmount, rate)], taxRule.Tax); }
            catch (ArgumentException e) { throw new HrValidationException("مبلغ أو نسبة غير صحيحة / " + e.Message); }
            lines.Add(new(bucket, bankRule.Company, bankRule.FlatTarget, line.CollectionAmount, rate, calculated.Gross,
                distribution.Id, distribution.Version, bankRule.Id, bankRule.Version, ids.Order().ToArray()));
        }
        var advances = input.Advances ?? [];
        Require(advances.Select(x => x.AdvanceId).Distinct().Count() == advances.Length, "لا يمكن خصم السلفة مرتين", "Duplicate advance deduction");
        CommissionCalculationResult result;
        try { result = CommissionCalculation.Preview(lines.Select(x => new CommissionCalculationLine(x.CollectionAmount, x.Rate)), taxRule.Tax, input.Bonus, advances.Sum(x => x.Amount), input.Deduction); }
        catch (ArgumentException e) { throw new HrValidationException("Invalid commission amounts / " + e.Message); }
        Require(result.Net >= 0, "الخصومات تتجاوز المستحق؛ راجع المبالغ", "Adjustments exceed the commission payable");
        var preview = new CommissionPreview(employee.Id, employee.FullName, employee.EmployeeNumber, employee.Position?.Name ?? "",
            bank.Id, bank.NameEnglish, input.Category, input.Date, input.Year, input.Month, lines.ToArray(), result.Gross,
            input.Bonus, result.Advances, input.Deduction, taxRule.Tax, result.Tax, result.Net, taxRule.Id, taxRule.Version, "");
        return preview with { Hash = Hash(new { preview, advances }) };
    }

    private async Task ValidateSourceAssignments(Guid[] ids, CommissionInput input, string bucket, CancellationToken ct)
    {
        var payments = await db.CollectionPayments.AsNoTracking().Where(x => ids.Contains(x.Id)).ToArrayAsync(ct);
        var receipts = await db.CollectionFinancialReceipts.AsNoTracking().Where(x => ids.Contains(x.CollectionPaymentId) && (x.Status == "POSTED" || x.Status == "CLEARED")).ToArrayAsync(ct);
        var assignments = await db.CommissionRecipients.AsNoTracking().Where(x => x.Active && x.BankId == input.BankId && x.Category == input.Category).ToArrayAsync(ct);
        var caseIds = payments.Select(x => x.CaseId).ToArray();
        var histories = await db.CollectionCaseBucketHistory.AsNoTracking().Where(x => caseIds.Contains(x.CaseId)).ToArrayAsync(ct);
        var buckets = await db.CollectionBucketDefinitions.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Code, ct);
        foreach (var payment in payments)
        {
            var collector = receipts.SingleOrDefault(x => x.CollectionPaymentId == payment.Id)?.CollectorId;
            var recipients = assignments.Where(x => x.CollectorUserId == collector && x.From <= payment.PaymentDate && (x.To == null || x.To >= payment.PaymentDate)).ToArray();
            Require(recipients.Length == 1 && recipients[0].EmployeeId == input.EmployeeId, "مستفيد التحصيل لا يطابق التكليف المعتمد", "Source payment recipient does not match its explicit dated assignment");
            var history = histories.Where(x => x.CaseId == payment.CaseId && DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.ChangedAt, OperatingSystem.IsWindows() ? "Egypt Standard Time" : "Africa/Cairo").DateTime) <= payment.PaymentDate).OrderByDescending(x => x.ChangedAt).FirstOrDefault();
            Require(history != null && buckets.TryGetValue(history.NewBucketId, out var code) && code.Trim().Equals(bucket, StringComparison.OrdinalIgnoreCase), "BKT لا يطابق سجل التحصيل التاريخي", "Bucket does not match dated source history");
        }
    }

    private CommissionView View(CommissionRecord row) => new(row.Id, "WORKBOOK", row.Status, row.Revision,
        JsonSerializer.Deserialize<CommissionPreview>(row.SnapshotJson, Json)!, row.AdvanceUses.Select(x => new CommissionAdvanceInput(x.AdvanceId, x.Amount)).ToArray(), row.JournalId, row.PaidOn);
    public async Task<CommissionView> GetAsync(Guid id, CancellationToken ct)
    {
        Access(); var row = await db.CommissionRecords.AsNoTracking().Include(x => x.AdvanceUses).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new HrNotFoundException("العمولة غير موجودة / Commission not found"); return View(row);
    }

    public async Task<CommissionView> SaveAsync(Guid? id, CommissionInput input, CancellationToken ct)
    {
        Manage(); await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        Require(input.RequestId != Guid.Empty, "معرّف الطلب مطلوب", "Request identifier is required");
        var existing = await db.CommissionRecords.Include(x => x.AdvanceUses).SingleOrDefaultAsync(x => x.RequestId == input.RequestId, ct);
        if (!id.HasValue && existing != null)
        {
            Require(JsonSerializer.Deserialize<CommissionPreview>(existing.SnapshotJson, Json)!.Hash == input.PreviewHash, "الطلب مستخدم بقيم مختلفة", "Request was already used with different values"); return View(existing);
        }
        var row = id.HasValue ? await db.CommissionRecords.Include(x => x.Sources).Include(x => x.AdvanceUses).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new HrNotFoundException("Commission not found") : new CommissionRecord { RequestId = input.RequestId, CreatedById = user.UserId, CreatedAt = DateTimeOffset.UtcNow };
        Require(row.Status == "DRAFT" && (!id.HasValue || input.Revision == row.Revision), "المسودة تغيّرت أو ليست قابلة للتعديل", "Draft changed or is no longer editable");
        var preview = await PreviewAsync(input, ct);
        Require(preview.Hash == input.PreviewHash, "اعرض معاينة جديدة؛ القواعد أو البيانات تغيّرت", "Preview again; rules or data changed");
        Require(!await db.CommissionRecords.AnyAsync(x => x.Id != row.Id && x.Status != "CANCELLED" && x.EmployeeId == input.EmployeeId && x.BankId == input.BankId && x.Category == input.Category && x.Year == input.Year && x.Month == input.Month, ct), "يوجد سجل لنفس الموظف والبنك والفئة والشهر؛ عدّل المسودة", "A record already exists for this employee, bank, category and period; edit its draft");
        await EnsureNoLegacy(input.EmployeeId, input.Category, input.Year, input.Month, ct);
        await CheckAdvances(input.EmployeeId, input.Advances ?? [], row.Id, input.Date, ct);
        var before = id.HasValue ? row.SnapshotJson : null;
        if (id.HasValue) { db.CommissionSourceUses.RemoveRange(row.Sources); db.CommissionAdvanceUses.RemoveRange(row.AdvanceUses); await db.SaveChangesAsync(ct); row.Sources.Clear(); row.AdvanceUses.Clear(); }
        var sourceIds = preview.Lines.SelectMany(x => x.PaymentIds).ToArray();
        Require(!await db.CommissionSourceUses.AnyAsync(x => sourceIds.Contains(x.PaymentId) && x.EmployeeId == input.EmployeeId && x.Category == input.Category && x.Year == input.Year && x.Month == input.Month, ct), "تم احتساب مصدر التحصيل مسبقًا", "Collection source already calculated for this recipient and period");
        row.EmployeeId = input.EmployeeId; row.BankId = input.BankId; row.EmployeeName = preview.EmployeeName; row.EmployeeCode = preview.EmployeeCode;
        row.JobTitle = preview.JobTitle; row.BankName = preview.BankName; row.Category = input.Category; row.Date = input.Date; row.Year = input.Year; row.Month = input.Month;
        row.SnapshotJson = JsonSerializer.Serialize(preview, Json); row.CollectionAmount = preview.Lines.Sum(x => x.CollectionAmount);
        row.Gross = preview.Gross; row.Bonus = preview.Bonus; row.Advances = preview.Advances; row.Deduction = preview.Deduction; row.TaxRate = preview.TaxRate; row.Tax = preview.Tax; row.Net = preview.Net; row.Revision++;
        row.Sources.AddRange(sourceIds.Select(payment => new CommissionSourceUse { RecordId = row.Id, PaymentId = payment, EmployeeId = row.EmployeeId, Category = row.Category, Year = row.Year, Month = row.Month }));
        row.AdvanceUses.AddRange((input.Advances ?? []).Select(x => new CommissionAdvanceUse { RecordId = row.Id, AdvanceId = x.AdvanceId, Amount = x.Amount }));
        if (!id.HasValue) db.CommissionRecords.Add(row);
        Audit(id.HasValue ? "CommissionDraftRecalculated" : "CommissionDraftCreated", row.Id, before, preview);
        await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return View(row);
    }

    private async Task EnsureNoLegacy(Guid employee, string category, int year, int month, CancellationToken ct)
    {
        var legacy = category == "COLLECTOR" ? await db.AccountingCollectorCommissions.AnyAsync(x => x.EmployeeId == employee && x.PeriodYear == year && x.PeriodMonth == month && x.Status != "CANCELLED", ct)
            : category == "SUPERVISOR" && await db.AccountingSupervisorCommissions.AnyAsync(x => x.EmployeeId == employee && x.PeriodYear == year && x.PeriodMonth == month && x.Status != "CANCELLED", ct);
        Require(!legacy, "يوجد سجل عمولة تاريخي لنفس الموظف والفئة والشهر؛ راجعه قبل إنشاء سجل جديد", "An existing legacy commission covers this employee/category/period; resolve it before creating a workbook commission");
    }

    public async Task<object[]> HistoryAsync(Guid id, CancellationToken ct)
    {
        Access(); return (await db.FinancialAuditLogs.AsNoTracking().Where(x => x.EntityType == "CommissionManagement" && x.EntityId == id).OrderByDescending(x => x.CreatedAt).Select(x => new { x.Action, x.CreatedAt, x.BeforeJson, x.AfterJson, x.Reason, actorName = x.Actor != null ? x.Actor.FullName : "" }).ToArrayAsync(ct)).Cast<object>().ToArray();
    }
}
