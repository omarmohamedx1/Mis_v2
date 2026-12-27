using MIS.Application.Scoring;
using MIS.Application.Common;
using MIS.Application.Interfaces;
using MIS.Domain.Constants;
using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence;
using MIS.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MIS.Domain.Tests;

public sealed class CollectionFinancialTargetCalculatorTests
{
    [Fact]
    public void Calculates_target_remaining_and_achievement_from_segment_amounts()
    {
        var result = CollectionFinancialTargetCalculator.Calculate(new("BKT1/STAB", 1_000_000m, 10_000m, 1.5m));
        Assert.Equal(15_000m, result.TargetAmount);
        Assert.Equal(5_000m, result.Remaining);
        Assert.Equal(66.67m, decimal.Round(result.AchievementPercent!.Value, 2));
    }

    [Fact]
    public void Zero_target_is_safe_and_overachievement_has_no_negative_remaining()
    {
        var zero = CollectionFinancialTargetCalculator.Calculate(new("BKT1/STAB", 0m, 10m, 1.5m));
        Assert.Equal(0m, zero.TargetAmount);
        Assert.Equal(0m, zero.Remaining);
        Assert.Null(zero.AchievementPercent);

        var exceeded = CollectionFinancialTargetCalculator.Calculate(new("BKT1/STAB", 1_000m, 2_000m, 1m));
        Assert.Equal(0m, exceeded.Remaining);
        Assert.Equal(20_000m, exceeded.AchievementPercent);
    }

    [Fact]
    public void Missing_values_remain_unknown_instead_of_becoming_zero()
    {
        var missingArrears = CollectionFinancialTargetCalculator.Calculate(new("BKT1/STAB", null, 0m, 1m));
        Assert.Null(missingArrears.TargetAmount);
        Assert.Null(missingArrears.Remaining);
        Assert.Null(CollectionFinancialTargetCalculator.SumKnown([10m, null]));
        Assert.Equal(0m, CollectionFinancialTargetCalculator.SumKnown([0m, 0m]));
    }

    [Fact]
    public void Approved_financial_target_cannot_be_edited_and_close_is_separately_auditable()
    {
        var actor = Guid.NewGuid();
        var target = new CollectionFinancialTarget(Guid.NewGuid(), Guid.NewGuid(), "ACT", new DateOnly(2026, 12, 1),
            "{}", actor, "Initial setup", DateTimeOffset.UtcNow);
        target.Review(actor, "Reviewed", DateTimeOffset.UtcNow);
        target.Approve(actor, "Approved", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => target.Edit("{}", actor, "try edit", DateTimeOffset.UtcNow));
        target.Close(actor, "Month closed", DateTimeOffset.UtcNow);
        Assert.Equal("CLOSED", target.Status);
        Assert.Throws<InvalidOperationException>(() => target.Close(actor, "Close again", DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Period_close_uses_finance_permission_and_preserves_audited_reason()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"financial-target-close-{Guid.NewGuid()}").Options;
        await using var db = new ApplicationDbContext(options);
        var actor = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var organization = new ClientOrganization("TARGET-BANK", "بنك", "Bank", "BANK", now);
        var portfolio = new CollectionPortfolio(organization.Id, "ACT", "محفظة", "Portfolio", "EGP", now, "ACT", "LOAN");
        var access = new CollectionUserAccess(actor, organization.Id, portfolio.Id, now);
        var target = new CollectionFinancialTarget(organization.Id, portfolio.Id, "ACT", new DateOnly(2026, 12, 1),
            "{}", actor, "Setup", now);
        target.Review(actor, "Reviewed", now);
        target.Approve(actor, "Approved", now);
        db.AddRange(organization, portfolio, access, target);
        await db.SaveChangesAsync();

        var service = new CollectionScoreService(db, new TestUser(actor, [], [SystemPermissionCodes.FinancePeriodClose]));
        var closed = await service.CloseAsync(organization.Id, portfolio.Id, "ACT", "2026-12",
            new(target.Version, "Finance month close"), default);

        Assert.Equal("CLOSED", closed.Portfolio.Status);
        Assert.True(closed.CanClose);
        Assert.Contains(closed.History, item => item.Action == "CLOSE" && item.Reason == "Finance month close");
        var denied = new CollectionScoreService(db, new TestUser(Guid.NewGuid(), [], []));
        await Assert.ThrowsAsync<HrForbiddenException>(() => denied.CloseAsync(organization.Id, portfolio.Id, "ACT",
            "2026-12", new(closed.Portfolio.Version!.Value, "Denied"), default));
    }

    private sealed record TestUser(Guid UserId, IReadOnlyCollection<string> Roles, IReadOnlyCollection<string> Permissions) : ICurrentUserContext
    {
        public string Username => "financial-target-test";
    }
}
