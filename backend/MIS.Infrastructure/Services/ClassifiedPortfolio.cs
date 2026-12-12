using Microsoft.EntityFrameworkCore;
using MIS.Domain.Constants;
using MIS.Domain.Entities;
using MIS.Infrastructure.Persistence;
using Npgsql;

namespace MIS.Infrastructure.Services;

/// <summary>
/// Finds or creates the single portfolio that carries a classification pair for an organization.
/// Organizations are never duplicated — only the portfolio row is added.
/// </summary>
internal static class ClassifiedPortfolio
{
    public static async Task<CollectionPortfolio> ResolveAsync(ApplicationDbContext db, Guid organizationId,
        string primary, string sub, CancellationToken token)
        => (await ResolveOrCreateAsync(db, organizationId, primary, sub, token)).Portfolio;

    public static async Task<(CollectionPortfolio Portfolio, bool Created)> ResolveOrCreateAsync(
        ApplicationDbContext db, Guid organizationId, string primary, string sub, CancellationToken token,
        Func<CollectionPortfolio, CollectionAuditLog?>? createAudit = null)
    {
        var (normalizedPrimary, normalizedSub) = PortfolioClassification.Require(primary, sub);
        var existing = await FindAsync(db, organizationId, normalizedPrimary, normalizedSub, token);
        if (existing is not null) return (existing, false);

        var display = PortfolioClassification.Display(normalizedPrimary);
        var subDisplay = PortfolioClassification.Display(normalizedSub);
        var baseCode = PortfolioClassification.Code(normalizedPrimary, normalizedSub);
        var code = baseCode;
        for (var suffix = 1; await db.CollectionPortfolios.AnyAsync(x => x.OrganizationId == organizationId && x.Code == code, token); suffix++)
            code = $"{baseCode}-SCORE-{suffix}";
        var portfolio = new CollectionPortfolio(organizationId, code,
            $"محفظة {display} - {subDisplay}", $"{display} - {subDisplay}", "EGP", DateTimeOffset.UtcNow,
            normalizedPrimary, normalizedSub);
        db.CollectionPortfolios.Add(portfolio);
        var audit = createAudit?.Invoke(portfolio);
        if (audit is not null) db.CollectionAuditLogs.Add(audit);
        try
        {
            await db.SaveChangesAsync(token);
            return (portfolio, true);
        }
        catch (DbUpdateException exception) when
            (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            if (audit is not null) db.Entry(audit).State = EntityState.Detached;
            db.Entry(portfolio).State = EntityState.Detached;
            existing = await FindAsync(db, organizationId, normalizedPrimary, normalizedSub, token);
            if (existing is null) throw;
            return (existing, false);
        }
    }

    private static Task<CollectionPortfolio?> FindAsync(ApplicationDbContext db, Guid organizationId,
        string primary, string sub, CancellationToken token) =>
        db.CollectionPortfolios.Include(x => x.Organization)
            .SingleOrDefaultAsync(x => x.OrganizationId == organizationId
                && x.PrimaryClassification == primary && x.SubClassification == sub, token);

    /// <summary>
    /// Falls back to the portfolio product (LOAN, VISA, AUTO) when the imported row carries no product type.
    /// CORP portfolios classify by segment rather than product, so they are left untouched.
    /// </summary>
    public static string? ProductTypeOrDefault(CollectionPortfolio portfolio, string? productType)
    {
        if (!string.IsNullOrWhiteSpace(productType)) return productType;
        if (portfolio.PrimaryClassification is not (CollectionsValues.PrimaryClassifications.Act or CollectionsValues.PrimaryClassifications.Wo)) return productType;
        return portfolio.SubClassification is { } product && CollectionsValues.SubClassifications.Products.Contains(product) ? product : productType;
    }
}
