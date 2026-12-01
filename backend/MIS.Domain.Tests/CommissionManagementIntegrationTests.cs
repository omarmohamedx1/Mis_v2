using System.Data;
using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using MIS.Application.Common;
using MIS.Application.DTOs.Accounting;
using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence;
using MIS.Infrastructure.Services;
using Xunit;

namespace MIS.Domain.Tests;

public sealed class CommissionManagementIntegrationTests
{
    [AccountingPostgresFact]
    public async Task Workbook_rules_classification_payment_reports_reversal_and_exports_are_atomic()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(Environment.GetEnvironmentVariable("MIS_ACCOUNTING_TEST_CONNECTION")!)
            .ReplaceService<IModelCustomizer, CommissionTestModelCustomizer>().Options;
        await using var db = new ApplicationDbContext(options);
        Assert.All(db.Model.GetEntityTypes(), x => Assert.Equal(CommissionTestModelCustomizer.Schema, x.GetSchema()));
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            await using (var command = db.Database.GetDbConnection().CreateCommand())
            { command.Transaction = tx.GetDbTransaction(); command.CommandText = db.Database.GenerateCreateScript(); command.CommandTimeout = 120; await command.ExecuteNonQueryAsync(); }
            var now = DateTimeOffset.UtcNow; var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, OperatingSystem.IsWindows() ? "Egypt Standard Time" : "Africa/Cairo").DateTime);
            var department = new Department("Commission test", "COMTEST", now); db.Departments.Add(department);
            var actor = new User("commission-test", "commission@example.invalid", "unused", "Test accountant", department.Id, now);
            var employee = new Employee("COM-001", "Test commission employee", department.Id, true, now);
            var bank = new ClientOrganization("COM-BANK", "بنك الاختبار", "Commission Test Bank", "BANK", now);
            db.Users.Add(actor); db.Employees.Add(employee); db.CollectionClientOrganizations.Add(bank); await db.SaveChangesAsync();
            var user = new BookTestPrincipal(actor.Id); var finance = new FinanceService(db, user); var book = new AccountingBookService(db, user, finance);
            var service = new CommissionManagementService(db, user, book, finance); await finance.InitializeYearAsync(today.Year, default);
            await Assert.ThrowsAsync<HrValidationException>(() => service.ImportPreviewAsync(new MemoryStream([1, 2, 3]), "COLLECTOR", today.Year, default));
            var accounts = await finance.GetAccountsAsync(default); Guid Account(string code) => accounts.Single(x => x.Code == code).Id;
            var rules = await service.RulesAsync(default);
            Assert.Equal(38, rules.Length); Assert.Equal(30, rules.Count(x => x.Kind == "DISTRIBUTION"));
            Assert.Equal(.25m, rules.Single(x => x.Kind == "DISTRIBUTION" && x.Company == 5m).Owner);
            Assert.Equal(.03125m, rules.Single(x => x.Kind == "DISTRIBUTION" && x.Company == 1m).Manager);
            var displayRates = await service.BankDistributionsAsync(default);
            var unconfiguredDisplay = displayRates.Single(x => x.BankRuleId == rules.Single(r => r.Kind == "BANK" && r.Company == 40).Id);
            Assert.Equal("UNCONFIGURED", unconfiguredDisplay.Status); Assert.Null(unconfiguredDisplay.Collector);
            var defaultDisplay = displayRates.Single(x => x.BankRuleId == rules.Single(r => r.Kind == "BANK" && r.Bucket == "BKT 1").Id);
            Assert.Equal("INHERITED", defaultDisplay.Status);
            Assert.Equal(rules.Single(x => x.Kind == "DISTRIBUTION" && x.Company == 12).Collector, defaultDisplay.Collector);
            var originalBank = rules.Single(x => x.Kind == "BANK" && x.Bucket == "BKT 1");
            // Explicit editable test rate, not a production default or an invented workbook rate.
            var distribution = rules.Single(x => x.Kind == "DISTRIBUTION" && x.Company == 12);
            CommissionRuleInput Rule(CommissionRateVersion r, decimal collector) => new(r.Id, r.Version, r.Kind, r.BankId, r.Bucket, r.Company, collector, 1, .5m, .25m, r.FlatTarget, r.Tax, r.From, r.To, r.Active);
            var editedRule = await service.SaveRuleAsync(Rule(distribution, 2), default);
            CommissionInput Input(string category = "COLLECTOR", int? month = null) => new(Guid.NewGuid(), employee.Id, bank.Id, category, today, today.Year, month ?? today.Month, [new("BKT 1", 100000m)]);
            var previews = new List<CommissionPreview>();
            foreach (var category in new[] { "COLLECTOR", "SUPERVISOR", "OWNER", "MANAGER" }) previews.Add(await service.PreviewAsync(Input(category), default));
            Assert.Equal(new[] { 1960m, 980m, 490m, 245m }, previews.Select(x => x.Net)); Assert.Equal(3675m, previews.Sum(x => x.Net));
            await Assert.ThrowsAsync<HrValidationException>(() => service.PreviewAsync(Input() with { Lines = [new("W.Off", 100)] }, default));
            var exact = await service.PreviewAsync(Input() with { Lines = [new("BKT 1", 513331.2724m)] }, default);
            Assert.Equal(513331.2724m, exact.Lines.Single().CollectionAmount); Assert.Equal(10266.63m, exact.Gross);
            var advance = await book.CreateAsync(new("ADVANCE", today.AddDays(-1), 500, Account("113100"), Account("110300"), "Commission test advance", null, employee.Id, null, Guid.NewGuid()), default);
            Assert.Null((await service.AdvancesAsync(employee.Id, default)).Single().Classification);
            async Task<CommissionView> Save(CommissionInput request)
            { var preview = await service.PreviewAsync(request, default); return await service.SaveAsync(null, request with { PreviewHash = preview.Hash }, default); }
            var input = Input() with { Advances = [new(advance.Id, 200)], Bonus = 100, Deduction = 50 };
            await Assert.ThrowsAsync<HrValidationException>(() => Save(input));
            await service.ClassifyAdvanceAsync(advance.Id, "SALARY", default); await Assert.ThrowsAsync<HrValidationException>(() => Save(input));
            await service.ClassifyAdvanceAsync(advance.Id, "COMMISSION", default);
            var row = await Save(input); Assert.Equal(1810m, row.Calculation.Net); Assert.Equal("DRAFT", row.Status);
            Assert.Equal(500, (await service.AdvancesAsync(employee.Id, default)).Single().Remaining);
            var journalCount = await db.JournalEntries.CountAsync();
            await Assert.ThrowsAsync<HrValidationException>(() => service.ActionAsync(row.Id, new("pay", row.Revision, true), default));
            row = await service.ActionAsync(row.Id, new("approve", row.Revision, true), default);
            Assert.Equal(journalCount, await db.JournalEntries.CountAsync()); Assert.Equal(200, (await service.AdvancesAsync(employee.Id, default)).Single().Reserved);
            await Assert.ThrowsAsync<HrValidationException>(() => service.ClassifyAdvanceAsync(advance.Id, "SALARY", default));
            await Assert.ThrowsAsync<HrConflictException>(() => book.CreateAsync(new("ADVANCE_REPAYMENT", today, 301, Account("113100"), Account("110300"), "Over reserved balance", null, employee.Id, advance.Id, Guid.NewGuid()), default));
            var before = await book.SummaryAsync(today, today, default);
            row = await service.ActionAsync(row.Id, new("pay", row.Revision, true), default);
            var paidAgain = await service.ActionAsync(row.Id, new("pay", row.Revision, true), default);
            Assert.Equal(row.JournalId, paidAgain.JournalId); Assert.Equal(journalCount + 1, await db.JournalEntries.CountAsync());
            var journal = await db.JournalEntries.Include(x => x.Lines).SingleAsync(x => x.Id == row.JournalId);
            Assert.Equal(2010, journal.Lines.Sum(x => x.Debit)); Assert.Equal(2010, journal.Lines.Sum(x => x.Credit));
            Assert.Equal(1810, journal.Lines.Single(x => x.AccountId == Account("110300")).Credit);
            Assert.Equal(200, journal.Lines.Single(x => x.AccountId == Account("113100")).Credit);
            var after = await book.SummaryAsync(today, today, default); var pnl = await book.ProfitLossAsync(today, today, default);
            Assert.Equal(2010, after.Expenses - before.Expenses); Assert.Equal(1810, after.CashOut - before.CashOut);
            Assert.Equal(-2010, after.CompanyIncome - before.CompanyIncome); Assert.Equal(2010, pnl.TotalExpenses); Assert.Equal(-2010, pnl.NetProfitLoss);
            Assert.Equal(300, (await service.AdvancesAsync(employee.Id, default)).Single().Remaining);
            Assert.Equal(300, (await book.AdvanceDetailsAsync(advance.Id, default)).Advance.Remaining);
            Assert.Equal(500, (await book.AdvancesAsync(new(AsOf: today.AddDays(-1), EmployeeId: employee.Id), default)).Items.Single().Remaining);
            await Assert.ThrowsAsync<HrValidationException>(() => Save(input with { RequestId = Guid.NewGuid() }));
            await Assert.ThrowsAsync<HrValidationException>(() => service.DeleteRuleAsync(editedRule.Id, default));
            var newRate = await service.SaveRuleAsync(Rule(editedRule, 3), default);
            Assert.Equal(1810, (await service.GetAsync(row.Id, default)).Calculation.Net);
            Assert.Equal(2940, (await service.PreviewAsync(Input(), default)).Net);
            var filter = new CommissionFilter(today, today);
            var report = await service.ListAsync(filter, default); Assert.Equal(1, report.TotalCount); Assert.Equal(1810, report.Totals.Net); Assert.Equal(1810, report.Paid);
            Assert.Empty((await service.ListAsync(new(today.AddDays(-1), today.AddDays(-1)), default)).Items);
            foreach (var language in new[] { "ar", "en" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                using var export = new XLWorkbook(new MemoryStream(await service.ExportAsync("records", filter, default)));
                Assert.Equal(1810, export.Worksheet(1).Cell(2, 16).GetValue<decimal>()); Assert.Equal(report.Totals.Net, export.Worksheet(1).Cell(3, 16).GetValue<decimal>());
                using var template = new XLWorkbook(new MemoryStream(await service.ExportAsync("template", filter, default)));
                Assert.Contains("Instructions!$B$2", template.Worksheet(1).Cell(2, 15).FormulaA1); Assert.DoesNotContain("$O$2", template.Worksheet(1).Cell(2, 15).FormulaA1);
            }
            var limited = new CommissionManagementService(db, new LimitedBookTestPrincipal(actor.Id, ["accounting.access"]), book, finance);
            await Assert.ThrowsAsync<HrForbiddenException>(() => limited.ClassifyAdvanceAsync(advance.Id, "SALARY", default));
            await Assert.ThrowsAsync<HrForbiddenException>(() => limited.SaveAsync(null, Input(), default));
            var reversed = await service.ActionAsync(row.Id, new("reverse", row.Revision, true, "Isolated test reversal"), default);
            Assert.Equal("CANCELLED", reversed.Status); Assert.Equal(500, (await service.AdvancesAsync(employee.Id, default)).Single().Remaining);
            Assert.Equal(0, (await book.ProfitLossAsync(today, today, default)).TotalExpenses);
            Assert.True((await service.HistoryAsync(advance.Id, default)).Length >= 2);
            // Original grouped worksheet shape; percentages are Excel fractions,
            // adjustments appear once, and total/explanatory rows are not imported.
            using var importBook = new XLWorkbook(); var sheet = importBook.AddWorksheet("Commissions");
            string[] headers = ["Date", "Name", "Job Title", "Bank", "Month", "Comm Company", "Bucket", "Flat - Target", "Collection Amount", "Commission Rate", "Commission Amount", "Bonus", "Commission Advances", "Deduction", "Tax", "Net Commission"];
            for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Cell(2, 1).Value = today.ToDateTime(TimeOnly.MinValue); sheet.Cell(2, 2).Value = employee.EmployeeNumber; sheet.Cell(2, 4).Value = bank.Code; sheet.Cell(2, 5).Value = today.Month;
            foreach (var r in new[] { 2, 3 }) { sheet.Cell(r, 6).Value = .12; sheet.Cell(r, 6).Style.NumberFormat.Format = "0.00000%"; sheet.Cell(r, 7).Value = "BKT 1"; sheet.Cell(r, 9).Value = 50000; sheet.Cell(r, 10).Value = .005; sheet.Cell(r, 10).Style.NumberFormat.Format = "0.00000%"; sheet.Cell(r, 11).Value = 250; }
            sheet.Cell(2, 12).Value = 100; sheet.Cell(2, 15).Value = 10; sheet.Cell(2, 16).Value = 590;
            sheet.Cell(4, 9).FormulaA1 = "SUM(I2:I3)"; sheet.Cell(5, 1).Value = "Tax is gross times configured tax";
            using var importStream = new MemoryStream(); importBook.SaveAs(importStream); importStream.Position = 0;
            var import = await service.ImportPreviewAsync(importStream, "OWNER", today.Year, default);
            Assert.Single(import.Rows); Assert.Empty(import.Rows[0].Errors); Assert.Equal(2, import.Rows[0].Input!.Lines.Length); Assert.Equal(590, import.Rows[0].Preview!.Net);
            var imported = await service.ImportConfirmAsync(new([import.Rows[0].Input!], ["confirmed"]), default);
            Assert.Single(imported); Assert.Equal("DRAFT", imported[0].Status);
            await Assert.ThrowsAsync<HrValidationException>(() => service.ImportConfirmAsync(new([import.Rows[0].Input!], ["confirmed"]), default));
            using var roundTrip = new MemoryStream(await service.ExportAsync("records", filter with { Category = "OWNER" }, default));
            var roundTripPreview = await service.ImportPreviewAsync(roundTrip, "OWNER", today.Year, default);
            Assert.Single(roundTripPreview.Rows); Assert.Empty(roundTripPreview.Rows[0].Errors); Assert.True(roundTripPreview.Rows[0].Duplicate);
            sheet.Cell(2, 13).Value = 100; sheet.Cell(2, 16).Value = 490;
            using var advanceImportStream = new MemoryStream(); importBook.SaveAs(advanceImportStream); advanceImportStream.Position = 0;
            var advanceImport = await service.ImportPreviewAsync(advanceImportStream, "SUPERVISOR", today.Year, default);
            Assert.NotNull(advanceImport.Rows[0].Input); Assert.Equal(100, advanceImport.Rows[0].ImportedAdvanceAmount); Assert.NotEmpty(advanceImport.Rows[0].Errors);
            var owner = await service.ActionAsync(imported[0].Id, new("approve", imported[0].Revision, true), default);
            await Assert.ThrowsAsync<HrValidationException>(() => service.ActionAsync(owner.Id, new("pay", owner.Revision, true), default));
            owner = await service.ActionAsync(owner.Id, new("pay", owner.Revision, true, ExpenseAccountId: Account("610170")), default);
            Assert.Equal(590, (await book.ProfitLossAsync(today, today, default)).TotalExpenses);
            var futureTax = (await service.RulesAsync(default)).Single(x => x.Kind == "TAX");
            await service.SaveRuleAsync(new(futureTax.Id, futureTax.Version, "TAX", null, "", 0, 0, 0, 0, 0, null, 3, today.AddDays(1), null, true), default);
            Assert.Equal(2, (await service.PreviewAsync(Input(), default)).TaxRate);
            using (var historicalTemplate = new XLWorkbook(new MemoryStream(await service.ExportAsync("template", filter, default))))
                Assert.Equal(.02m, historicalTemplate.Worksheet("Instructions").Cell(2, 2).GetValue<decimal>());
            // The unmodified supplied workbook is read only when explicitly provided
            // by the test runner; its employee example remains inside the rollback.
            var workbookPath = Environment.GetEnvironmentVariable("MIS_COMMISSION_WORKBOOK_PATH");
            if (!string.IsNullOrWhiteSpace(workbookPath))
            {
                using var sourceBook = new XLWorkbook(workbookPath); var source = sourceBook.Worksheet("حساب العمولات");
                var sample = new Employee("WORKBOOK-TEST", source.Cell(2, 2).GetString(), department.Id, true, now);
                var sampleBank = new ClientOrganization("WORKBOOK-BANK", source.Cell(2, 4).GetString(), source.Cell(2, 4).GetString(), "BANK", now);
                db.Employees.Add(sample); db.CollectionClientOrganizations.Add(sampleBank); await db.SaveChangesAsync();
                await using var originalFile = File.OpenRead(workbookPath);
                var originalImport = await service.ImportPreviewAsync(originalFile, "SUPERVISOR", 2026, default);
                Assert.Single(originalImport.Rows); Assert.NotEmpty(originalImport.Rows[0].Errors);
                Assert.Contains(originalImport.Rows[0].Input!.Lines, x => x.CollectionAmount == 513331.2724m);
                Assert.Equal(0, await db.CommissionRecords.CountAsync(x => x.EmployeeId == sample.Id));
            }
            var portfolio = new CollectionPortfolio(bank.Id, "TEST", "اختبار", "Test", "EGP", now);
            var customer = new CollectionCustomer(bank.Id, "CUSTOMER", "عميل اختبار", "Test customer", now);
            var bucket = new DelinquencyBucketDefinition(bank.Id, portfolio.Id, "BKT 1", "اختبار", "Test", 0, 30, 1, now);
            db.CollectionPortfolios.Add(portfolio); db.CollectionCustomers.Add(customer); db.CollectionBucketDefinitions.Add(bucket);
            var collectionCase = new CollectionCase(portfolio.Id, customer.Id, "TEST-CASE", "TEST-ACCOUNT", 100000, 100000, 100000, 10, bucket.Id, now);
            db.CollectionCases.Add(collectionCase); db.CollectionCaseBucketHistory.Add(new(collectionCase.Id, null, bucket.Id, "Test dated bucket", "MANUAL", actor.Id, now.AddDays(-2)));
            var payment = new CollectionPayment(collectionCase.Id, 10000, today, "CASH", "TEST-PAYMENT", actor.Id, null, now); payment.Review(actor.Id, true, null, false, now);
            var pending = new CollectionPayment(collectionCase.Id, 99999, today, "CASH", "TEST-PENDING", actor.Id, null, now);
            db.CollectionPayments.AddRange(payment, pending);
            var receipt = new CollectionFinancialReceipt(payment.Id, bank.Id, 10000, "EGP", "CASH", "COMPANY", null, actor.Id, null, now);
            receipt.LinkPostedJournal(advance.JournalEntryId); db.CollectionFinancialReceipts.Add(receipt);
            await db.SaveChangesAsync();
            var missing = await service.AutomaticAsync(new(today.Year, today.Month, "MANAGER"), default); Assert.Empty(missing.Inputs); Assert.Single(missing.Issues);
            await service.SaveRecipientAsync(new() { BankId = bank.Id, CollectorUserId = actor.Id, EmployeeId = employee.Id, Category = "MANAGER", From = today.AddYears(-1), Active = true }, default);
            var automatic = await service.AutomaticAsync(new(today.Year, today.Month, "MANAGER"), default);
            Assert.Single(automatic.Inputs); Assert.Empty(automatic.Issues); Assert.Equal(10000, automatic.Inputs[0].Lines.Single().CollectionAmount);
            Assert.Equal(payment.Id, automatic.Inputs[0].Lines.Single().PaymentIds!.Single());
            await service.ImportConfirmAsync(new(automatic.Inputs, []), default);
            Assert.Empty((await service.AutomaticAsync(new(today.Year, today.Month, "MANAGER"), default)).Inputs);
            await Assert.ThrowsAsync<HrValidationException>(() => service.PreviewAsync(automatic.Inputs[0] with { Category = "COLLECTOR" }, default));
            var scopedBank = await service.SaveRuleAsync(new(null, 0, "BANK", bank.Id, "BKT DISPLAY", 12, 0, 0, 0, 0, 10, 0, today, null, true), default);
            var scopedDistribution = await service.SaveRuleAsync(new(null, 0, "DISTRIBUTION", bank.Id, "", 12, 0, .03125m, .125m, .0625m, null, 0, today, null, true), default);
            // A future edit must not conceal the currently applicable historical version.
            await service.SaveRuleAsync(new(scopedDistribution.Id, scopedDistribution.Version, "DISTRIBUTION", bank.Id, "", 12, 9, 8, 7, 6, null, 0, today.AddDays(1), null, true), default);
            var journalsBeforeDisplay = await db.JournalEntries.CountAsync(); var auditBeforeDisplay = await db.FinancialAuditLogs.CountAsync();
            var scopedDisplay = (await service.BankDistributionsAsync(default)).Single(x => x.BankRuleId == scopedBank.Id);
            Assert.Equal("INHERITED", scopedDisplay.Status); Assert.Equal(0m, scopedDisplay.Collector); Assert.Equal(.03125m, scopedDisplay.Supervisor);
            Assert.Equal(scopedDistribution.Id, scopedDisplay.DistributionRuleId); Assert.Equal(bank.Id, scopedDisplay.DistributionBankId);
            Assert.Equal(journalsBeforeDisplay, await db.JournalEntries.CountAsync()); Assert.Equal(auditBeforeDisplay, await db.FinancialAuditLogs.CountAsync());
        }
        finally { CultureInfo.CurrentUICulture = culture; await tx.RollbackAsync(); }
    }
}
public sealed class CommissionTestModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public static string Schema { get; } = "codex_commissions_" + Guid.NewGuid().ToString("N");
    public override void Customize(ModelBuilder modelBuilder, DbContext context) { base.Customize(modelBuilder, context); foreach (var entity in modelBuilder.Model.GetEntityTypes()) entity.SetSchema(Schema); }
}
