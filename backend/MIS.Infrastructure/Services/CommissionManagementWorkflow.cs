using System.Data;
using Microsoft.EntityFrameworkCore;
using MIS.Application.Common;
using MIS.Application.DTOs.Accounting;
using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence.Configurations;

namespace MIS.Infrastructure.Services;

public sealed partial class CommissionManagementService
{
    public async Task<CommissionView> ActionAsync(Guid id, CommissionAction input, CancellationToken ct)
    {
        if (input.Operation == "approve") Approve(); else Manage();
        Require(input.Confirmed, "التأكيد مطلوب", "Confirmation is required");
        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        var row = await db.CommissionRecords.Include(x => x.AdvanceUses).ThenInclude(x => x.Advance).Include(x => x.Sources).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new HrNotFoundException("Commission not found");
        if (input.Operation == "pay" && row.Status == "PAID") return View(row);
        Require(row.Revision == input.Revision, "السجل تغيّر؛ حدّث الصفحة", "Record changed; reload before continuing");
        var before = new { row.Status, row.JournalId, row.PaidOn };
        if (input.Operation == "delete")
        {
            Require(row.Status == "DRAFT", "الحذف للمسودات فقط", "Only drafts can be deleted"); row.Status = "CANCELLED"; db.CommissionSourceUses.RemoveRange(row.Sources);
        }
        else if (input.Operation == "approve")
        {
            Require(row.Status == "DRAFT", "الاعتماد للمسودات فقط", "Only drafts can be approved");
            await CheckAdvances(row.EmployeeId, row.AdvanceUses.Select(x => new CommissionAdvanceInput(x.AdvanceId, x.Amount)).ToArray(), row.Id, row.Date, ct);
            await ValidateSources(row, ct); row.Status = "APPROVED";
        }
        else if (input.Operation == "pay")
        {
            Require(row.Status == "APPROVED", "اعتمد العمولة قبل الصرف", "Approve the commission before payment");
            Require(!await db.AccountingEmployeePayrolls.AnyAsync(x => x.EmployeeId == row.EmployeeId && x.Period.Year == row.Year && x.Period.Month == row.Month && x.Status == "PAID" && x.Commissions > 0, ct), "العمولة مصروفة داخل المرتب", "A commission component was already paid in payroll for this period");
            await EnsureNoLegacy(row.EmployeeId, row.Category, row.Year, row.Month, ct);
            await CheckAdvances(row.EmployeeId, row.AdvanceUses.Select(x => new CommissionAdvanceInput(x.AdvanceId, x.Amount)).ToArray(), row.Id, Today(), ct);
            await ValidateSources(row, ct);
            await PostPayment(row, input.ExpenseAccountId, ct); row.Status = "PAID"; row.PaidOn = Today();
        }
        else if (input.Operation == "reverse")
        {
            Require(row.Status == "PAID" && row.JournalId.HasValue && !string.IsNullOrWhiteSpace(input.Reason), "عكس الصرف يتطلب قيدًا وسببًا", "A paid journal and reversal reason are required");
            await finance.ReverseJournalAsync(row.JournalId!.Value, new(input.Reason!), ct);
            row.Status = "CANCELLED"; // Finance reversal synchronizes commission state and source reservations.
        }
        else throw new HrValidationException("إجراء غير معروف / Unsupported commission action");
        row.Revision++; Audit("Commission" + input.Operation, id, before, new { row.Status, row.JournalId, row.PaidOn }, input.Reason);
        await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return View(row);
    }
    private async Task ValidateSources(CommissionRecord row, CancellationToken ct)
    {
        var ids = row.Sources.Select(x => x.PaymentId).ToArray();
        Require(!await db.CollectionPayments.AnyAsync(x => ids.Contains(x.Id) && x.Status != "APPROVED", ct), "أحد التحصيلات لم يعد معتمدًا", "A source collection is no longer approved");
    }
    private async Task PostPayment(CommissionRecord row, Guid? expenseAccountId, CancellationToken ct)
    {
        var today = Today(); var expenseAmount = row.Net + row.Advances;
        if (expenseAmount == 0) return;
        var period = await db.AccountingPeriods.SingleOrDefaultAsync(x => x.LegalEntityId == FinanceSeed.LegalEntityId && x.StartDate <= today && x.EndDate >= today, ct);
        if (period == null) { period = new(FinanceSeed.LegalEntityId, today.Year, today.Month, $"{today:yyyy-MM}", new(today.Year, today.Month, 1), new(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))); db.AccountingPeriods.Add(period); }
        Require(period.Status == "OPEN", "الفترة المحاسبية مغلقة", "Accounting period is closed");
        var accounts = await db.FinanceAccounts.Where(x => x.LegalEntityId == FinanceSeed.LegalEntityId && x.IsActive && x.PostingAllowed).ToArrayAsync(ct);
        // Preserve existing accounts for legacy categories; require an explicit account
        // selection for the newly introduced Owner/Manager roles.
        var expense = expenseAccountId.HasValue ? accounts.SingleOrDefault(x => x.Id == expenseAccountId && x.AccountType == "EXPENSE" && !x.IsCashAccount && x.ControlAccountType == null)
            : row.Category == "COLLECTOR" ? accounts.SingleOrDefault(x => x.Code == "610170")
            : row.Category == "SUPERVISOR" ? accounts.SingleOrDefault(x => x.Code == "610180") : null;
        var cash = accounts.SingleOrDefault(x => x.Id == FinanceSeed.OperatingCashAccountId && x.IsCashAccount);
        Require(expense != null && cash != null, "حسابات العمولة والخزينة غير مهيأة", "Commission expense and cash accounts must be configured");
        var description = $"Commission {row.Category} {row.EmployeeCode} {row.Year}-{row.Month:00}";
        var journal = new JournalEntry(FinanceSeed.LegalEntityId, period.Id, null, "COMMISSION_PAYMENT", today, today, "EGP", description, user.UserId, DateTimeOffset.UtcNow);
        journal.AddLine(expense!.Id, expenseAmount, 0, expenseAmount, 0, 1, description);
        if (row.Net > 0) journal.AddLine(cash!.Id, 0, row.Net, 0, row.Net, 1, description);
        foreach (var use in row.AdvanceUses)
            journal.AddLine(use.Advance.AccountId, 0, use.Amount, 0, use.Amount, 1, "Commission advance settlement " + use.Advance.DocumentNumber);
        journal.Post($"COM-{today:yyyyMMdd}-{journal.Id:N}"[..35], user.UserId, DateTimeOffset.UtcNow, true);
        db.JournalEntries.Add(journal); row.JournalId = journal.Id;
    }
}
