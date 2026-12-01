using Microsoft.EntityFrameworkCore;
using MIS.Application.DTOs.Accounting;
using MIS.Domain.Entities;

namespace MIS.Infrastructure.Services;

public sealed partial class CommissionManagementService
{
    public async Task<CommissionPage> ListAsync(CommissionFilter filter, CancellationToken ct)
    {
        Access(); Dates(filter.From, filter.To);
        Require(filter.Page > 0 && filter.PageSize is > 0 and <= 200, "الصفحة غير صحيحة", "Invalid pagination");
        var q = db.CommissionRecords.AsNoTracking().Include(x => x.AdvanceUses).Where(x => x.Date >= filter.From && x.Date <= filter.To);
        if (filter.Category != null) q = q.Where(x => x.Category == filter.Category);
        if (filter.BankId.HasValue) q = q.Where(x => x.BankId == filter.BankId);
        if (filter.Year.HasValue) q = q.Where(x => x.Year == filter.Year);
        if (filter.Month.HasValue) q = q.Where(x => x.Month == filter.Month);
        if (!string.IsNullOrWhiteSpace(filter.Status)) q = q.Where(x => x.Status == filter.Status);
        else q = q.Where(x => x.Status != "CANCELLED");
        if (!string.IsNullOrWhiteSpace(filter.Search)) { var search = filter.Search.Trim().ToLower(); q = q.Where(x => x.EmployeeName.ToLower().Contains(search) || x.EmployeeCode.ToLower().Contains(search)); }
        var rows = (await q.ToArrayAsync(ct)).Select(View).ToList();
        // Legacy amounts are never recalculated under workbook rules. Unknown
        // bank/BKT/tax columns remain visibly unavailable in the UI and exports.
        if (filter.BankId == null && string.IsNullOrWhiteSpace(filter.Bucket))
        {
            if (filter.Category == null || filter.Category == "COLLECTOR")
            {
                var legacy = await db.AccountingCollectorCommissions.AsNoTracking().Include(x => x.CollectorUser).ThenInclude(x => x.Employee).Where(x => (!filter.Year.HasValue || x.PeriodYear == filter.Year) && (!filter.Month.HasValue || x.PeriodMonth == filter.Month)).ToArrayAsync(ct);
                rows.AddRange(legacy.Select(x => Legacy(x.Id, "COLLECTOR", x.Status, x.EmployeeId, x.CollectorUser.FullName, x.CollectorUser.Employee?.EmployeeNumber ?? "", x.PeriodYear, x.PeriodMonth, x.CreatedAt, x.CollectedAmount, x.CommissionAmount, x.Adjustments, x.FinalCommission)));
            }
            if (filter.Category == null || filter.Category == "SUPERVISOR")
            {
                var legacy = await db.AccountingSupervisorCommissions.AsNoTracking().Include(x => x.SupervisorUser).ThenInclude(x => x.Employee).Where(x => (!filter.Year.HasValue || x.PeriodYear == filter.Year) && (!filter.Month.HasValue || x.PeriodMonth == filter.Month)).ToArrayAsync(ct);
                rows.AddRange(legacy.Select(x => Legacy(x.Id, "SUPERVISOR", x.Status, x.EmployeeId, x.SupervisorUser.FullName, x.SupervisorUser.Employee?.EmployeeNumber ?? "", x.PeriodYear, x.PeriodMonth, x.CreatedAt, x.TeamCollectedAmount, x.CommissionAmount, x.Adjustments, x.FinalCommission)));
            }
        }
        rows = rows.Where(x => x.Calculation.Date >= filter.From && x.Calculation.Date <= filter.To
            && (filter.Status != null ? x.Status == filter.Status : x.Status != "CANCELLED")
            && (string.IsNullOrWhiteSpace(filter.Search) || (x.Calculation.EmployeeName + " " + x.Calculation.EmployeeCode).Contains(filter.Search.Trim(), StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrWhiteSpace(filter.Bucket) || x.Calculation.Lines.Any(l => l.Bucket.Equals(filter.Bucket.Trim(), StringComparison.OrdinalIgnoreCase)))).ToList();
        var total = new CommissionTotals(rows.Sum(x => x.Calculation.Lines.Sum(l => l.CollectionAmount)), rows.Sum(x => x.Calculation.Gross), rows.Sum(x => x.Calculation.Bonus), rows.Sum(x => x.Calculation.Advances), rows.Sum(x => x.Calculation.Deduction), rows.Sum(x => x.Calculation.Tax), rows.Sum(x => x.Calculation.Net));
        return new(rows.OrderByDescending(x => x.Calculation.Date).ThenBy(x => x.Id).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToArray(), rows.Count, total,
            rows.Where(x => x.Status is "APPROVED" or "PAID").Sum(x => x.Calculation.Net), rows.Where(x => x.Status == "PAID").Sum(x => x.Calculation.Net),
            rows.Where(x => x.Status is not ("PAID" or "CANCELLED")).Sum(x => x.Calculation.Net),
            Categories.Select(category => new CommissionCategoryTotal(category, rows.Where(x => x.Calculation.Category == category).Sum(x => x.Calculation.Net), rows.Count(x => x.Calculation.Category == category))).ToArray());
    }

    private static CommissionView Legacy(Guid id, string category, string status, Guid? employee, string name, string code,
        int year, int month, DateTimeOffset createdAt, decimal collection, decimal gross, decimal adjustment, decimal net)
    {
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(createdAt, OperatingSystem.IsWindows() ? "Egypt Standard Time" : "Africa/Cairo").DateTime);
        var line = new CommissionLineSnapshot("", 0, null, collection, 0, gross, Guid.Empty, 0, Guid.Empty, 0, []);
        return new(id, "LEGACY_" + category, status, 0, new(employee ?? Guid.Empty, name, code, "", Guid.Empty, "", category, date, year, month,
            [line], gross, Math.Max(adjustment, 0), 0, Math.Max(-adjustment, 0), 0, 0, net, Guid.Empty, 0, ""), [], null, null);
    }

    public async Task<CommissionAutomaticPreview> AutomaticAsync(CommissionAutomaticRequest input, CancellationToken ct)
    {
        Access(); Require(input.Year is >= 2000 and <= 2100 && input.Month is >= 1 and <= 12 && Categories.Contains(input.Category), "فترة أو فئة غير صحيحة", "Invalid period or category");
        var from = new DateOnly(input.Year, input.Month, 1); var to = from.AddMonths(1).AddDays(-1);
        var payments = await db.CollectionPayments.AsNoTracking().Where(x => x.Status == "APPROVED" && x.PaymentDate >= from && x.PaymentDate <= to)
            .Select(x => new { x.Id, x.CaseId, x.Amount, x.PaymentDate, BankId = x.Case.Portfolio.OrganizationId }).ToArrayAsync(ct);
        var ids = payments.Select(x => x.Id).ToArray();
        var receipts = await db.CollectionFinancialReceipts.AsNoTracking().Where(x => ids.Contains(x.CollectionPaymentId) && (x.Status == "POSTED" || x.Status == "CLEARED")).ToArrayAsync(ct);
        var assignments = await db.CommissionRecipients.AsNoTracking().Where(x => x.Active && x.Category == input.Category).ToArrayAsync(ct);
        var caseIds = payments.Select(x => x.CaseId).Distinct().ToArray();
        var histories = await db.CollectionCaseBucketHistory.AsNoTracking().Where(x => caseIds.Contains(x.CaseId)).ToArrayAsync(ct);
        var buckets = await db.CollectionBucketDefinitions.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Code, ct);
        var used = await db.CommissionSourceUses.AsNoTracking().Where(x => ids.Contains(x.PaymentId) && x.Category == input.Category && x.Year == input.Year && x.Month == input.Month).ToArrayAsync(ct);
        var items = new List<(Guid Employee, Guid Bank, string Bucket, Guid Payment, decimal Amount)>(); var issues = new List<string>();
        foreach (var payment in payments)
        {
            var collector = receipts.SingleOrDefault(x => x.CollectionPaymentId == payment.Id)?.CollectorId;
            var recipient = assignments.Where(x => x.BankId == payment.BankId && x.CollectorUserId == collector && x.From <= payment.PaymentDate && (x.To == null || x.To >= payment.PaymentDate)).ToArray();
            if (recipient.Length != 1) { issues.Add($"{payment.Id}: يلزم تعيين مستفيد صريح / Configure an explicit recipient for this bank, collector and date"); continue; }
            if (used.Any(x => x.PaymentId == payment.Id && x.EmployeeId == recipient[0].EmployeeId)) continue;
            var history = histories.Where(x => x.CaseId == payment.CaseId && DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.ChangedAt, OperatingSystem.IsWindows() ? "Egypt Standard Time" : "Africa/Cairo").DateTime) <= payment.PaymentDate).OrderByDescending(x => x.ChangedAt).FirstOrDefault();
            if (history == null || !buckets.TryGetValue(history.NewBucketId, out var bucket)) { issues.Add($"{payment.Id}: لا يوجد BKT تاريخي مؤكد / Missing dated bucket history; current bucket is not assumed"); continue; }
            items.Add((recipient[0].EmployeeId, payment.BankId, bucket, payment.Id, payment.Amount));
        }
        var inputs = new List<CommissionInput>(); var previews = new List<CommissionPreview>();
        foreach (var group in items.GroupBy(x => new { x.Employee, x.Bank }))
        {
            var lines = group.GroupBy(x => x.Bucket).Select(x => new CommissionLineInput(x.Key, x.Sum(p => p.Amount), x.Select(p => p.Payment).ToArray())).ToArray();
            var request = new CommissionInput(Guid.NewGuid(), group.Key.Employee, group.Key.Bank, input.Category, to, input.Year, input.Month, lines);
            try { Require(!await db.CommissionRecords.AnyAsync(x => x.EmployeeId == request.EmployeeId && x.BankId == request.BankId && x.Category == request.Category && x.Year == request.Year && x.Month == request.Month && x.Status != "CANCELLED", ct), "\u064a\u0648\u062c\u062f \u0633\u062c\u0644 \u0644\u0647\u0630\u0647 \u0627\u0644\u0641\u062a\u0631\u0629", "A record already covers this period; review its draft before adding new sources"); await EnsureNoLegacy(request.EmployeeId, request.Category, input.Year, input.Month, ct); var preview = await PreviewAsync(request, ct); inputs.Add(request with { PreviewHash = preview.Hash }); previews.Add(preview); }
            catch (MIS.Application.Common.HrValidationException e) { issues.Add($"{group.Key.Employee}: {e.Message}"); }
        }
        return new(inputs.ToArray(), previews.ToArray(), issues.ToArray());
    }
}
