using System.Data;
using Microsoft.EntityFrameworkCore;
using MIS.Application.Common;
using MIS.Application.DTOs.Accounting;
using MIS.Domain.Entities;

namespace MIS.Infrastructure.Services;

public sealed partial class CommissionManagementService
{
    // Read-only settings projection. BANK role fields are unused placeholders;
    // financial calculations resolve the separate DISTRIBUTION rule instead.
    public async Task<CommissionBankDistribution[]> BankDistributionsAsync(CancellationToken ct)
    {
        Access(); var asOf = Today(); var effective = await EffectiveRules(asOf, ct);
        var banks = await db.CommissionRateVersions.AsNoTracking().Where(x => x.Kind == "BANK" && !x.Superseded).ToArrayAsync(ct);
        return banks.Select(bank =>
        {
            var candidates = effective.Where(x => x.Kind == "DISTRIBUTION" && x.Company == bank.Company).ToArray();
            var specific = candidates.Where(x => bank.BankId.HasValue && x.BankId == bank.BankId).ToArray();
            var selected = specific.Length > 0 ? specific : candidates.Where(x => x.BankId == null).ToArray();
            var source = selected.Length == 1 ? selected[0] : null;
            return new CommissionBankDistribution(bank.Id, asOf, source != null ? "INHERITED" : selected.Length == 0 ? "UNCONFIGURED" : "CONFLICT",
                source?.Id, source?.BankId, source?.Version, source?.Collector, source?.Supervisor, source?.Owner, source?.Manager);
        }).ToArray();
    }
    public async Task<CommissionRateVersion[]> RulesAsync(CancellationToken ct)
    {
        Access(); return await db.CommissionRateVersions.AsNoTracking().Where(x => !x.Superseded).OrderBy(x => x.Kind).ThenBy(x => x.Company).ToArrayAsync(ct);
    }
    public async Task<CommissionRateVersion> SaveRuleAsync(CommissionRuleInput input, CancellationToken ct)
    {
        Manage(); Dates(input.From, input.To);
        Require(input.Kind is "DISTRIBUTION" or "BANK" or "TAX", "نوع القاعدة غير صحيح", "Invalid rule type");
        foreach (var value in new[] { input.Company, input.Collector, input.Supervisor, input.Owner, input.Manager, input.Tax }) Percent(value);
        if (input.FlatTarget.HasValue) Percent(input.FlatTarget.Value);
        Require(input.Kind != "BANK" || !string.IsNullOrWhiteSpace(input.Bucket) && input.Bucket.Trim().Length <= 80, "اسم BKT مطلوب", "A bucket name of up to 80 characters is required");
        if (input.BankId.HasValue) Require(await db.CollectionClientOrganizations.AnyAsync(x => x.Id == input.BankId, ct), "البنك غير موجود", "Bank not found");
        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        var previous = input.Id.HasValue ? await db.CommissionRateVersions.SingleOrDefaultAsync(x => x.Id == input.Id, ct) : null;
        Require(!input.Id.HasValue || previous != null && !previous.Superseded && previous.Version == input.Version, "القاعدة تغيّرت؛ حدّث الصفحة", "Rule changed; reload before editing");
        var bucket = input.Kind == "BANK" ? input.Bucket.Trim().ToUpperInvariant() : "";
        var candidates = await db.CommissionRateVersions.Where(x => x.Id != input.Id && !x.Superseded && x.Active && x.Kind == input.Kind && x.BankId == input.BankId).ToListAsync(ct);
        Require(!input.Active || !candidates.Any(x => (input.Kind == "TAX" || input.Kind == "BANK" && x.Bucket == bucket || input.Kind == "DISTRIBUTION" && x.Company == input.Company) && x.From <= (input.To ?? DateOnly.MaxValue) && (x.To ?? DateOnly.MaxValue) >= input.From), "تعارض قواعد سارية في نفس الفترة والنطاق", "Active rules overlap for the same scope and effective period");
        var next = new CommissionRateVersion { FamilyId = previous?.FamilyId ?? Guid.NewGuid(), Version = (previous?.Version ?? 0) + 1,
            Kind = input.Kind, BankId = input.BankId, Bucket = bucket, Company = input.Company, Collector = input.Collector, Supervisor = input.Supervisor,
            Owner = input.Owner, Manager = input.Manager, FlatTarget = input.FlatTarget, Tax = input.Tax, From = input.From, To = input.To, Active = input.Active };
        Audit("CommissionRuleVersioned", next.FamilyId, previous, next);
        if (previous != null) previous.Superseded = true;
        db.CommissionRateVersions.Add(next); await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return next;
    }
    public async Task DeleteRuleAsync(Guid id, CancellationToken ct)
    {
        Manage(); await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        var row = await db.CommissionRateVersions.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new HrNotFoundException("Rule not found");
        var taxReference = System.Text.Json.JsonSerializer.Serialize(new { taxRuleId = id });
        var distributionReference = System.Text.Json.JsonSerializer.Serialize(new { lines = new[] { new { distributionRuleId = id } } });
        var bankReference = System.Text.Json.JsonSerializer.Serialize(new { lines = new[] { new { bankRuleId = id } } });
        Require(!await db.CommissionRecords.AnyAsync(x => EF.Functions.JsonContains(x.SnapshotJson, taxReference) || EF.Functions.JsonContains(x.SnapshotJson, distributionReference) || EF.Functions.JsonContains(x.SnapshotJson, bankReference), ct), "القاعدة مستخدمة؛ عطّلها بدل الحذف", "Rule is used; deactivate it instead");
        Require(!row.Superseded, "لا يمكن حذف نسخة تاريخية", "Historical versions cannot be deleted");
        Audit("CommissionRuleDeleted", row.FamilyId, row, null); db.CommissionRateVersions.Remove(row); await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct);
    }
    public async Task<object> LookupsAsync(CancellationToken ct)
    {
        Access();
        return new {
            employees = await db.Employees.AsNoTracking().Where(x => !x.IsArchived).OrderBy(x => x.EmployeeNumber).Select(x => new { x.Id, name = x.FullName, code = x.EmployeeNumber, jobTitle = x.Position != null ? x.Position.Name : "" }).ToArrayAsync(ct),
            banks = await db.CollectionClientOrganizations.AsNoTracking().Select(x => new { x.Id, name = x.NameEnglish, nameArabic = x.NameArabic }).ToArrayAsync(ct),
            collectors = await db.Users.AsNoTracking().Select(x => new { x.Id, name = x.FullName, x.EmployeeId }).ToArrayAsync(ct),
            expenseAccounts = await db.FinanceAccounts.AsNoTracking().Where(x => x.IsActive && x.PostingAllowed && x.AccountType == "EXPENSE" && !x.IsCashAccount && x.ControlAccountType == null).Select(x => new { x.Id, name = x.NameEnglish, nameArabic = x.NameArabic, x.Code }).ToArrayAsync(ct),
            canReverse = Admin || user.Permissions.Contains("finance.transaction.reverse"),
            canManage = Admin || user.Permissions.Contains("accounting.commission.manage"), canApprove = Admin || user.Permissions.Contains("accounting.commission.approve")
        };
    }
    public async Task<CommissionRecipient[]> RecipientsAsync(CancellationToken ct)
    {
        Access(); return await db.CommissionRecipients.AsNoTracking().OrderBy(x => x.Category).ToArrayAsync(ct);
    }
    public async Task<CommissionRecipient> SaveRecipientAsync(CommissionRecipient input, CancellationToken ct)
    {
        Manage(); Dates(input.From, input.To); Require(Categories.Contains(input.Category), "فئة غير صحيحة", "Invalid category");
        Require(await db.Employees.AnyAsync(x => x.Id == input.EmployeeId, ct) && await db.Users.AnyAsync(x => x.Id == input.CollectorUserId, ct) && await db.CollectionClientOrganizations.AnyAsync(x => x.Id == input.BankId, ct), "اختيار موظف ومحصل وبنك صحيح مطلوب", "Choose a valid employee, collector and bank");
        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        Require(!input.Active || !await db.CommissionRecipients.AnyAsync(x => x.Id != input.Id && x.Active && x.BankId == input.BankId && x.CollectorUserId == input.CollectorUserId && x.Category == input.Category && x.From <= (input.To ?? DateOnly.MaxValue) && (x.To == null || x.To >= input.From), ct), "تعارض تكليف مستفيدين", "Recipient assignments overlap");
        var row = await db.CommissionRecipients.SingleOrDefaultAsync(x => x.Id == input.Id, ct);
        if (row == null) { row = input; if (row.Id == Guid.Empty) row.Id = Guid.NewGuid(); db.CommissionRecipients.Add(row); Audit("CommissionRecipientCreated", row.Id, null, row); }
        else { Audit("CommissionRecipientChanged", row.Id, row, input); db.Entry(row).CurrentValues.SetValues(input); }
        await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return row;
    }
    public async Task<CommissionAdvanceView[]> AdvancesAsync(Guid? employeeId, CancellationToken ct)
    {
        Access(); var balances = await book.AdvancesAsync(new(EmployeeId: employeeId), ct);
        var ids = balances.Items.Select(x => x.Id).ToArray();
        var classifications = await db.AccountingBookEntries.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.AdvanceClassification, ct);
        var reserved = await db.CommissionAdvanceUses.Where(x => ids.Contains(x.AdvanceId) && x.Record.Status == "APPROVED").GroupBy(x => x.AdvanceId).Select(x => new { Id = x.Key, Amount = x.Sum(a => a.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        return balances.Items.Select(x => new CommissionAdvanceView(x.Id, x.EmployeeName, x.EmployeeNumber, x.DocumentNumber, classifications.GetValueOrDefault(x.Id), x.Remaining, reserved.GetValueOrDefault(x.Id))).ToArray();
    }
    public async Task ClassifyAdvanceAsync(Guid id, string classification, CancellationToken ct)
    {
        Manage(); Require(classification is "SALARY" or "COMMISSION", "اختر سلفة مرتب أو سلفة عمولة", "Choose Salary Advance or Commission Advance");
        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        var row = await db.AccountingBookEntries.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new HrNotFoundException("Advance not found");
        var eligible = (await AdvancesAsync(row.EmployeeId, ct)).SingleOrDefault(x => x.Id == id);
        Require(eligible != null && eligible.Remaining > 0 && eligible.Reserved == 0, "السلفة مسددة أو محجوزة لعمولة معتمدة", "Only outstanding, unreserved advances can be classified");
        Require(!await db.CommissionAdvanceUses.AnyAsync(x => x.AdvanceId == id && x.Record.Status == "PAID", ct), "السلفة لها تسوية عمولة؛ التصنيف محفوظ", "Classification is locked after a commission settlement");
        Audit("AdvanceClassified", id, new { row.AdvanceClassification }, new { AdvanceClassification = classification }); row.AdvanceClassification = classification;
        await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct);
    }
    private async Task CheckAdvances(Guid employee, CommissionAdvanceInput[] inputs, Guid recordId, DateOnly date, CancellationToken ct)
    {
        var eligible = (await AdvancesAsync(employee, ct)).ToDictionary(x => x.Id);
        foreach (var input in inputs)
        {
            Require(input.Amount > 0 && decimal.Round(input.Amount, 2) == input.Amount, "مبلغ خصم السلفة غير صحيح", "Invalid advance deduction amount");
            Require(eligible.TryGetValue(input.AdvanceId, out var value) && value.Classification == "COMMISSION", "السلفة ليست مصنفة سلفة عمولة لهذا الموظف", "Only explicitly classified commission advances for this employee may be deducted");
            var reserved = await db.CommissionAdvanceUses.Where(x => x.AdvanceId == input.AdvanceId && x.RecordId != recordId && x.Record.Status == "APPROVED").SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
            Require(input.Amount <= value!.Remaining - reserved, "خصم السلفة يتجاوز الرصيد المتاح", "Advance deduction exceeds the available outstanding balance");
            Require(await db.AccountingBookEntries.AnyAsync(x => x.Id == input.AdvanceId && x.DeletedAt == null && x.JournalEntry.Status == "POSTED" && x.TransactionDate <= date, ct), "السلفة غير مرحلة أو لاحقة لتاريخ العمولة", "Advance must be posted on or before the commission date");
        }
    }
}
