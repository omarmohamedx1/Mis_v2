using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MIS.Application.Common;
using MIS.Application.DTOs.Collections;
using MIS.Application.Interfaces;
using MIS.Domain.Entities;
using MIS.Infrastructure.Files;
using MIS.Infrastructure.Persistence;
using MIS.Infrastructure.Services;
using Npgsql;
using Xunit;

namespace MIS.Domain.Tests;

public sealed class ScorePostgresFactAttribute : FactAttribute
{
    public ScorePostgresFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MIS_SCORE_TEST_CONNECTION")))
            Skip = "Requires a separately restored local mis_score_validation_* database.";
    }
}

public sealed class CollectionScorePostgresTests
{
    [ScorePostgresFact]
    public async Task Existing_directory_and_new_scopes_work_on_Postgres_without_changing_original_records()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MIS_SCORE_TEST_CONNECTION")!);
        Assert.Equal("127.0.0.1", connection.Host); Assert.Equal(55447, connection.Port);
        Assert.StartsWith("mis_score_validation_", connection.Database);
        var root = Environment.GetEnvironmentVariable("MIS_SCORE_TEST_FILES")!;
        Assert.False(string.IsNullOrWhiteSpace(root));
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection.ConnectionString).Options);
        var actor = await db.Users.Where(x => x.IsActive).Select(x => x.Id).FirstAsync();
        var files = new LocalHrFileStorage(Options.Create(new HrFileStorageOptions { RootPath = root }));
        var service = new CollectionScoreService(db, new Principal(actor), files);
        var existing = await service.GetOrganizationsAsync(default);
        Assert.True(existing.Count(x => x.OrganizationType == "BANK") >= 16);
        foreach (var org in existing)
        {
            var portfolios = await service.GetAllPortfoliosAsync(org.Id, default);
            foreach (var p in portfolios)
            {
                var dashboard = await service.GetDashboardAsync(org.Id, p.PrimaryClassification ?? "GENERAL", p.Id, "2026-11", default);
                Assert.Equal(6, dashboard.Buckets.Count);
            }
        }

        var now = DateTimeOffset.UtcNow;
        var testScopes = new List<object>();
        decimal? referenceScore = null;
        foreach (var kind in new[] { "BANK", "CONSUMER_FINANCE", "FINANCIAL_INSTITUTION", "OTHER" })
        {
            var org = new ClientOrganization("SCORE-" + Guid.NewGuid().ToString("N")[..8], "Score test", "Score test", kind, now);
            db.Add(org);
            var portfolios = new List<CollectionPortfolio>();
            foreach (var (type, sub) in new[] { ("ACT", "LOAN"), ("ACT", "VISA"), ("ACT", "AUTO"), ("WO", "LOAN"), ("WO", "VISA"), ("WO", "AUTO"), ("CORP", "ACT"), ("CORP", "WO") })
                portfolios.Add(new(org.Id, type + "-" + sub, type + " " + sub, type + " " + sub, "EGP", now, type, sub));
            portfolios.Add(new(org.Id, "MAIN", "Unclassified", "Unclassified", "EGP", now));
            db.AddRange(portfolios); await db.SaveChangesAsync();
            Assert.Equal(9, (await service.GetAllPortfoliosAsync(org.Id, default)).Count);
            Assert.Contains(await service.GetOrganizationsAsync(default), x => x.Id == org.Id);
            foreach (var p in portfolios)
            {
                var type = p.PrimaryClassification ?? "GENERAL";
                var result = await service.GetDashboardAsync(org.Id, type, p.Id, "2026-11", default);
                Assert.True(result.CanEditTargets); Assert.True(result.UsesReferenceDefaults);
                Assert.Equal(new[] { "STAB", "NORM", "FWD" }, result.Buckets.First().Categories.Select(x => x.Category));
                Assert.Equal("MORE", result.Buckets.Last().Categories.Single().Category);
            }
            var main = portfolios.First();
            var opening = new StringBuilder("Account No,Customer Name,Current BKT,Current Balance,StartingTotal Dues,Payment,BKT0,BKT1,BKT2,BKT3,BKT4,BKT5\n");
            var cases = new List<CollectionCase>();
            foreach (var paid in new[] { 0, 16 })
            {
                var customer = new CollectionCustomer(org.Id, Guid.NewGuid().ToString("N"), "Synthetic", "Synthetic", now);
                var bucket = new DelinquencyBucketDefinition(org.Id, main.Id, "T"+paid, "BKT2", "BKT2", paid, paid+1, paid+1, now);
                var item = new CollectionCase(main.Id, customer.Id, Guid.NewGuid().ToString("N"), "ACCOUNT-"+paid, 100, 16, 16, 40, bucket.Id, now);
                item.ApplyImportedDeskFields(null, null, "BKT2");
                db.AddRange(customer, bucket, item); cases.Add(item);
                var line = $"{item.AccountReference},Synthetic,BKT2,100,16,{paid},1,5,5,5,0,0\n";
                opening.Append(line); if (paid == 0) opening.Append(line); // identical duplicate must count once
                if (paid > 0)
                {
                    foreach (var (amount, date, approve, reverse) in new[] { (16m,new DateOnly(2026,11,15),true,false), (999m,new DateOnly(2026,12,1),true,false),
                        (999m,new DateOnly(2026,11,15),false,false), (999m,new DateOnly(2026,11,15),true,true) })
                    {
                        var payment = new CollectionPayment(item.Id, amount, date, "CASH", Guid.NewGuid().ToString("N"), actor, null, now);
                        if (approve) payment.Review(actor, true, null, false, now);
                        // Reversal journal FKs require real journals; unapproved/date isolation are covered here,
                        // and reversal filtering has a separate service unit test.
                        if (!reverse) db.Add(payment);
                    }
                }
            }
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(opening.ToString()));
            var stored = await files.SaveAsync("score-test", "opening.csv", "text/csv", stream, 100000, default);
            var import = new BankPortfolioImport(org.Id, main.Id, "Opening", "opening.csv", "text/csv", 100, "synthetic", stored.StorageKey, 3, actor, now);
            import.Complete(now, 2, 0, 1, 0); db.Add(import); await db.SaveChangesAsync();
            var source = await service.GetSourceAsync(org.Id, "ACT", main.Id, "2026-11", default);
            await service.SaveSourceAsync(org.Id, "ACT", main.Id, new("2026-11", source.Version, import.Id, true, true, "SYSTEM", source.Fields), default);
            var before = await service.GetDashboardAsync(org.Id, "ACT", main.Id, "2026-11", default);
            Assert.Equal(2, before.Summary.PeriodCaseCount); Assert.Equal(16m, before.Summary.Paid);
            var bkt = before.Buckets.Single(x => x.Code == "BKT2");
            SaveCollectionScoreCellRequest Cell(string c, decimal? t, decimal? w) => new(c, 999, 999, t, 999, 999, 99, w, 999, 999);
            var request = new SaveCollectionScoreBucketRequest("2026-11", bkt.Version,
                [Cell("STAB", null, null), Cell("BWD", 20, 9), Cell("NORM", 10, 4), Cell("FWD", 40, 17)]);
            var saved = await service.SaveBucketAsync(org.Id, "ACT", main.Id, "BKT2", request, default);
            Assert.Equal(2, saved.CaseCount); Assert.Equal(200m, saved.ActualBalance);
            Assert.Equal(21.6m, saved.Score);
            referenceScore ??= saved.Score; Assert.Equal(referenceScore, saved.Score);
            await Assert.ThrowsAsync<HrConflictException>(() => service.SaveBucketAsync(org.Id, "ACT", main.Id, "BKT2", request, default));
            db.ChangeTracker.Clear();
            var otherMonth = await service.GetDashboardAsync(org.Id, "ACT", main.Id, "2026-12", default);
            Assert.Null(otherMonth.Summary.Paid); Assert.True(otherMonth.UsesReferenceDefaults);
            var sibling = await service.GetDashboardAsync(org.Id, "ACT", portfolios[1].Id, "2026-11", default);
            Assert.Null(sibling.Summary.Paid);
            Assert.Equal(20m, sibling.Buckets.Single(x => x.Code == "BKT2").Categories.Single(x => x.Category == "BWD").TargetPercent);
            Assert.Equal(4, (await service.GetHistoryAsync(org.Id, "ACT", main.Id, "2026-11", "BKT2", 1, 50, default)).Count);
            var badSource = await service.GetSourceAsync(org.Id, "ACT", portfolios[1].Id, "2026-11", default);
            await Assert.ThrowsAsync<HrValidationException>(() => service.SaveSourceAsync(org.Id, "ACT", portfolios[1].Id,
                new("2026-11", badSource.Version, import.Id, true, true, "SYSTEM", badSource.Fields), default));
            db.ChangeTracker.Clear();
            testScopes.Add(new { organizationId = org.Id, portfolioId = main.Id, type = "ACT", period = "2026-11", kind });
        }
        await File.WriteAllTextAsync(Path.Combine(root, "test-scopes.json"), JsonSerializer.Serialize(testScopes));
    }

    private sealed record Principal(Guid UserId) : ICurrentUserContext
    {
        public string Username => "score-isolated-test";
        public IReadOnlyCollection<string> Roles => ["Admin"];
        public IReadOnlyCollection<string> Permissions => ["*"];
    }
}
