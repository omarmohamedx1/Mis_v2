using System.Data;
using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using MIS.Application.Common;
using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence;
using MIS.Infrastructure.Persistence.Configurations;
using MIS.Infrastructure.Services;
using Xunit;

namespace MIS.Domain.Tests;

public sealed class ProfitLossPostgresTests
{
    [AccountingPostgresFact]
    public async Task Claims_totals_dates_receipts_expenses_and_bilingual_exports_match_on_postgres()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("MIS_ACCOUNTING_TEST_CONNECTION"))
            .ReplaceService<IModelCustomizer, BookTestModelCustomizer>().Options;
        await using var db = new ApplicationDbContext(options);
        Assert.All(db.Model.GetEntityTypes(), x => Assert.Equal(BookTestModelCustomizer.Schema, x.GetSchema()));
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            await using (var command = db.Database.GetDbConnection().CreateCommand())
            {
                command.Transaction = tx.GetDbTransaction();
                command.CommandText = db.Database.GenerateCreateScript();
                await command.ExecuteNonQueryAsync();
            }
            var now = DateTimeOffset.UtcNow;
            var from = new DateOnly(2026, 11, 10); var to = from.AddDays(2);
            var department = new Department("P&L test", "PL", now);
            var user = new User("pltest", "pl@example.invalid", "unused", "P&L test", department.Id, now);
            db.AddRange(department, user); await db.SaveChangesAsync();
            var principal = new BookTestPrincipal(user.Id);
            var finance = new FinanceService(db, principal);
            await finance.InitializeYearAsync(2026, default);
            var accounts = await finance.GetAccountsAsync(default);
            Guid Account(string code) => accounts.Single(x => x.Code == code).Id;
            var asset = new FinanceAccount(Guid.NewGuid(), FinanceSeed.LegalEntityId, "119901", "Claims", "Claims", "ASSET", "DEBIT", true);
            var clearing = new FinanceAccount(Guid.NewGuid(), FinanceSeed.LegalEntityId, "219901", "Claims", "Claims", "LIABILITY", "CREDIT", true);
            db.AddRange(asset, clearing); await db.SaveChangesAsync();
            var book = new AccountingBookService(db, principal, finance,
                Options.Create(new ClaimReceiptOptions { AssetAccountId = asset.Id, ClearingAccountId = clearing.Id }));
            var claims = new FinanceClaimsService(db, principal, book, finance);
            await book.CreateAsync(new("PETTY", from, 40m, Account("610110"), Account("110300"), "Test expense", null), default);
            var before = await book.ProfitLossAsync(from, to, default);
            Assert.Equal(40m, before.TotalExpenses);
            FinanceClaim Claim(string serial, DateOnly date, decimal amount) => new(serial, null, "Test bank", "Monthly", "2026-11",
                date, amount, 14, 2, null, false, null, user.Id, now);
            var unpaid = Claim("UNPAID", from, 100);
            var partial = Claim("PARTIAL", from.AddDays(1), 200);
            var paid = Claim("PAID", to, 300);
            var cancelled = Claim("CANCELLED", from, 1000); cancelled.Cancel(user.Id, now);
            var deleted = Claim("DELETED", from, 1000); deleted.SoftDelete(user.Id, now);
            db.AddRange(unpaid, partial, paid, cancelled, deleted,
                Claim("BEFORE", from.AddDays(-1), 1000), Claim("AFTER", to.AddDays(1), 1000));
            await db.SaveChangesAsync();
            var request = new MIS.Application.DTOs.Finance.ConfirmFinanceClaimReceiptRequest(to.AddDays(1), 50, Guid.NewGuid());
            await claims.ConfirmReceiptAsync(partial.Id, request, default);
            await claims.ConfirmReceiptAsync(partial.Id, request, default);
            await claims.ConfirmReceiptAsync(partial.Id, new(to.AddDays(1), 25, Guid.NewGuid()), default);
            await claims.ConfirmReceiptAsync(paid.Id, new(to.AddDays(1), 336, Guid.NewGuid()), default);
            Assert.Equal("PENDING", unpaid.Status); Assert.Equal("PENDING", partial.Status); Assert.Equal("RECEIVED", paid.Status);
            var journals = await db.JournalEntries.CountAsync();
            var entries = await db.AccountingBookEntries.CountAsync();
            var summary = await book.SummaryAsync(from, to.AddDays(1), default);
            var report = await book.ProfitLossAsync(from, to, default);
            Assert.Equal(672m, report.TotalClaims); // 112 + 224 + 336, full Total after VAT and withholding.
            Assert.Equal(before.TotalExpenses, report.TotalExpenses);
            Assert.Equal(632m, report.NetProfitLoss);
            Assert.Equal(report.TotalClaims - report.TotalExpenses, report.NetProfitLoss);
            var transactions = Assert.Single(report.ClaimCategories).Transactions;
            Assert.Equal(3, transactions.Count);
            Assert.Equal(new[] { "UNPAID", "PARTIAL", "PAID" }, transactions.Select(x => x.JournalNumber));
            Assert.Equal(new[] { 112m, 224m, 336m }, transactions.Select(x => x.Amount));
            Assert.Equal(112m, (await book.ProfitLossAsync(from, from, default)).TotalClaims);
            Assert.Equal(224m, (await book.ProfitLossAsync(from.AddDays(1), from.AddDays(1), default)).TotalClaims);
            Assert.Equal(336m, (await book.ProfitLossAsync(to, to, default)).TotalClaims);
            Assert.Equal(1120m, (await book.ProfitLossAsync(to.AddDays(1), to.AddDays(1), default)).TotalClaims);
            var empty = await book.ProfitLossAsync(to.AddDays(2), to.AddDays(2), default);
            Assert.Equal(0m, empty.TotalClaims); Assert.Empty(empty.ClaimCategories);
            await Assert.ThrowsAsync<HrValidationException>(() => book.ProfitLossAsync(to, from, default));
            foreach (var language in new[] { "en", "ar" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                using var workbook = new XLWorkbook(new MemoryStream(await book.ExportAsync("profit-loss", new(From: from, To: to), default)));
                var sheet = workbook.Worksheet(1);
                Assert.Equal(language == "ar" ? "إجمالي المطالبات" : "Total Claims", sheet.Cell(7, 1).GetString());
                Assert.Equal(report.TotalClaims, sheet.Cell(7, 2).GetValue<decimal>());
                Assert.Equal(report.TotalExpenses, sheet.Cell(8, 2).GetValue<decimal>());
                Assert.Equal(report.NetProfitLoss, sheet.Cell(9, 2).GetValue<decimal>());
                var rows = workbook.Worksheet(2).RowsUsed().Where(x => x.RowNumber() >= 7).ToArray();
                Assert.Equal(4, rows.Length);
                Assert.Equal(672m, rows.Take(3).Sum(x => x.Cell(6).GetValue<decimal>()));
                Assert.Equal(40m, rows.Last().Cell(6).GetValue<decimal>());
            }
            Assert.Equal(journals, await db.JournalEntries.CountAsync());
            Assert.Equal(entries, await db.AccountingBookEntries.CountAsync());
            Assert.False(db.ChangeTracker.HasChanges());
            var after = await book.SummaryAsync(from, to.AddDays(1), default);
            Assert.Equal(summary.CompanyIncome, after.CompanyIncome);
            Assert.Equal(summary.CashIn, after.CashIn); Assert.Equal(summary.CashOut, after.CashOut);
            Console.WriteLine("PASS PostgreSQL: 3 claims counted once; totals 672 claims, 40 expenses, 632 profit; inclusive dates, partial receipts, excluded claims, Arabic/English Excel, no report writes.");
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
            await tx.RollbackAsync();
        }
    }
    [AccountingPostgresFact]
    public async Task Approved_management_examples_share_expenses_and_keep_income_independent()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("MIS_ACCOUNTING_TEST_CONNECTION"))
            .ReplaceService<IModelCustomizer, BookTestModelCustomizer>().Options;
        await using var db = new ApplicationDbContext(options);
        Assert.All(db.Model.GetEntityTypes(), x => Assert.Equal(BookTestModelCustomizer.Schema, x.GetSchema()));
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            await using (var command = db.Database.GetDbConnection().CreateCommand())
            {
                command.Transaction = tx.GetDbTransaction();
                command.CommandText = db.Database.GenerateCreateScript();
                await command.ExecuteNonQueryAsync();
            }
            var now = new DateTimeOffset(2026, 11, 10, 10, 0, 0, TimeSpan.Zero);
            var from = new DateOnly(2026, 11, 10); var to = from.AddDays(2);
            var department = new Department("P&L test", "PL", now);
            var user = new User("pltest", "pl@example.invalid", "unused", "P&L test", department.Id, now);
            db.AddRange(department, user); await db.SaveChangesAsync();
            var principal = new BookTestPrincipal(user.Id);
            var finance = new FinanceService(db, principal);
            await finance.InitializeYearAsync(2026, default);
            var accounts = await finance.GetAccountsAsync(default);
            Guid Account(string code) => accounts.Single(x => x.Code == code).Id;
            var asset = new FinanceAccount(Guid.NewGuid(), FinanceSeed.LegalEntityId, "119901", "Claims", "Claims", "ASSET", "DEBIT", true);
            var clearing = new FinanceAccount(Guid.NewGuid(), FinanceSeed.LegalEntityId, "219901", "Claims", "Claims", "LIABILITY", "CREDIT", true);
            db.AddRange(asset, clearing); await db.SaveChangesAsync();
            var book = new AccountingBookService(db, principal, finance,
                Options.Create(new ClaimReceiptOptions { AssetAccountId = asset.Id, ClearingAccountId = clearing.Id }));
            var claims = new FinanceClaimsService(db, principal, book, finance);
            var employee = new Employee("PL-EMP", "Employee", department.Id, true, now);
            var period = new AccountingPayrollPeriod(2026, 11, user.Id, now);
            var rule = new AccountingCommissionRule("PL-C", "Commission", "Commission", "COLLECTOR", "FIXED_AMOUNT", null, 50000, from, user.Id, now);
            db.AddRange(employee, period, rule); await db.SaveChangesAsync();
            var payroll = new AccountingEmployeePayroll(period.Id, employee.Id, employee.EmployeeNumber, "Employee", null, null, 55000, 0, null, now);
            payroll.ApplyComponents(0, 0, 0, 5000, 0, null, now);
            payroll.Approve(now); payroll.MarkPaid(now);
            var transport = new AccountingTransportationClaim(employee.Id, from, 50000, "Travel", user.Id, now);
            transport.Approve(user.Id, now); transport.MarkPaid(now);
            var commission = new AccountingCollectorCommission(2026, 11, user.Id, employee.Id, 1, 500000, 500000, rule.Id, 1, 10, 50000, "[]", now);
            commission.Approve(now); commission.MarkPaid(now);
            var claim = new FinanceClaim("BASE", null, "Bank", "Monthly", "2026-11", from, 500000, 0, 0, null, false, null, user.Id, now);
            db.AddRange(payroll, transport, commission, claim); await db.SaveChangesAsync();
            var expense = await book.CreateAsync(new("PETTY", from, 50000, Account("610110"), Account("110300"), "Expense", null), default);
            var income = await book.CreateAsync(new("INCOME", from, 300000, Account("210300"), Account("110300"), "Income", null), default);
            async Task Check(decimal expectedClaims, decimal expectedIncome, decimal expectedExpense, decimal remaining, decimal profit)
            {
                var summary = await book.SummaryAsync(from, to, default);
                var pl = await book.ProfitLossAsync(from, to, default);
                Assert.Equal(expectedClaims, pl.TotalClaims);
                Assert.Equal(expectedIncome, summary.TotalCompanyIncome);
                Assert.Equal(expectedExpense, summary.Expenses);
                Assert.Equal(summary.Expenses, pl.TotalExpenses);
                Assert.Equal(remaining, summary.CompanyIncome);
                Assert.Equal(profit, pl.NetProfitLoss);
                Assert.Equal(expectedExpense, pl.ExpenseCategories.Sum(x => x.Amount));
                using var json = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(pl,
                    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
                Assert.Equal(expectedClaims, json.RootElement.GetProperty("totalClaims").GetDecimal());
                Assert.Equal(System.Text.Json.JsonValueKind.Number, json.RootElement.GetProperty("totalClaims").ValueKind);
                Assert.False(json.RootElement.TryGetProperty("totalRevenue", out _));
            }
            await Check(500000, 300000, 200000, 100000, 300000);
            Console.WriteLine("PASS acceptance 1: claims 500000, income 300000, expenses 200000, remaining 100000, profit 300000");
            foreach (var status in new[] { "PENDING", "APPROVED", "REJECTED", "CANCELLED" })
            {
                var excluded = new AccountingTransportationClaim(employee.Id, from, 9999, status, user.Id, now);
                if (status == "APPROVED") excluded.Approve(user.Id, now);
                if (status == "REJECTED") excluded.Reject(user.Id, now);
                if (status == "CANCELLED") excluded.Cancel(now);
                db.Add(excluded);
            }
            await db.SaveChangesAsync();
            await Check(500000, 300000, 200000, 100000, 300000);
            // Posting an already included legacy payment moves its source to the ledger, never adds it twice.
            foreach (var source in new MIS.Application.DTOs.Accounting.AccountingPaidSource[] {
                new("PAYROLL", payroll.Id, "SALARY", payroll.NetSalary, employee.Id, "Salary", from),
                new("TRANSPORT", transport.Id, "TRANSPORTATION", transport.Amount, employee.Id, "Travel", from),
                new("COLLECTOR", commission.Id, "COLLECTOR_COMMISSION", commission.FinalCommission, employee.Id, "Commission", from) })
            {
                await book.RecordPaidSourceAsync(source, default); await book.RecordPaidSourceAsync(source, default);
            }
            await Check(500000, 300000, 200000, 100000, 300000);
            var extraClaim = new FinanceClaim("EXTRA", null, "Bank", "Monthly", "2026-11", to, 50000, 0, 0, null, false, null, user.Id, now);
            db.Add(extraClaim); await db.SaveChangesAsync();
            await Check(550000, 300000, 200000, 100000, 350000);
            Console.WriteLine("PASS acceptance 2: claims 550000, income 300000, expenses 200000, remaining 100000, profit 350000");
            extraClaim.SoftDelete(user.Id, now); await db.SaveChangesAsync();
            var extraIncome = await book.CreateAsync(new("INCOME", to, 50000, Account("210300"), Account("110300"), "Extra income", null), default);
            await Check(500000, 350000, 200000, 150000, 300000);
            Console.WriteLine("PASS acceptance 3: claims 500000, income 350000, expenses 200000, remaining 150000, profit 300000");
            await book.DeleteAsync(extraIncome.Id, new(true), default);
            var extraExpense = await book.CreateAsync(new("PETTY", to, 10000, Account("610110"), Account("110300"), "Extra expense", null), default);
            await Check(500000, 300000, 210000, 90000, 290000);
            Console.WriteLine("PASS acceptance 4: claims 500000, income 300000, expenses 210000, remaining 90000, profit 290000");
            foreach (var language in new[] { "ar", "en" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                using var incomeExport = new XLWorkbook(new MemoryStream(await book.ExportAsync("company-income", new(From: from, To: to, Category: "INCOME"), default)));
                Assert.Equal(300000m, incomeExport.Worksheet(1).Cell(7, 2).GetValue<decimal>());
                Assert.Equal(210000m, incomeExport.Worksheet(1).Cell(8, 2).GetValue<decimal>());
                Assert.Equal(90000m, incomeExport.Worksheet(1).Cell(9, 2).GetValue<decimal>());
                using var plExport = new XLWorkbook(new MemoryStream(await book.ExportAsync("profit-loss", new(From: from, To: to), default)));
                Assert.Equal(500000m, plExport.Worksheet(1).Cell(7, 2).GetValue<decimal>());
                Assert.Equal(210000m, plExport.Worksheet(1).Cell(8, 2).GetValue<decimal>());
                Assert.Equal(290000m, plExport.Worksheet(1).Cell(9, 2).GetValue<decimal>());
            }
            // Existing correction workflow deletes/replaces a recorded expense; reports recalculate on read.
            await book.DeleteAsync(extraExpense.Id, new(true), default);
            await Check(500000, 300000, 200000, 100000, 300000);
            await book.CreateAsync(new("PETTY", to, 20000, Account("610110"), Account("110300"), "Corrected expense", null), default);
            await Check(500000, 300000, 220000, 80000, 280000);
            await claims.ConfirmReceiptAsync(claim.Id, new(to, 100000, Guid.NewGuid()), default);
            await Check(500000, 300000, 220000, 80000, 280000);
            claim.SoftDelete(user.Id, now); await db.SaveChangesAsync();
            await Check(0, 300000, 220000, 80000, -220000);
            await book.DeleteAsync(income.Id, new(true), default);
            await Check(0, 0, 220000, -220000, -220000);
            var beforePeriod = await book.SummaryAsync(from.AddDays(-1), from.AddDays(-1), default);
            Assert.Equal(0m, beforePeriod.TotalCompanyIncome); Assert.Equal(0m, beforePeriod.Expenses);
            Assert.Equal(0m, beforePeriod.CompanyIncome);
            var empty = await book.ProfitLossAsync(to.AddDays(1), to.AddDays(1), default);
            Assert.Equal(0m, empty.TotalClaims); Assert.Equal(0m, empty.TotalExpenses);
            Assert.Equal(0m, empty.NetProfitLoss);
            // Same-day reports exclude costs and income from other dates.
            var lastDay = await book.SummaryAsync(to, to, default);
            Assert.Equal(0m, lastDay.TotalCompanyIncome); Assert.Equal(20000m, lastDay.Expenses);
            Assert.Equal(-20000m, lastDay.CompanyIncome);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
            await tx.RollbackAsync();
        }
    }
}
