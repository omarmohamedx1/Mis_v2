using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MIS.Domain.Entities;

namespace MIS.Infrastructure.Services;

public sealed partial class CollectionScoreService
{
    private static bool UsesReferenceDefaults(string settingsJson, DateOnly period, bool hasSavedRows)
    {
        var settings = JsonNode.Parse(settingsJson);
        var month = FormatPeriod(period);
        var policy = settings?["scoreTargetPeriods"]?[month]?["useReferenceDefaults"];
        if (policy is not null) return policy.GetValue<bool>();
        // Backward compatibility is scoped to an already configured month, never a bank ID.
        // Existing blank fields retain their former interpretation without rewriting history.
        return hasSavedRows || settings?["scorePeriods"]?[month] is not null;
    }

    private async Task PreserveTargetPolicyAsync(Guid organizationId, string type, Guid portfolioId, DateOnly period, CancellationToken token)
    {
        var portfolio = await _db.CollectionPortfolios.SingleAsync(x => x.Id == portfolioId && x.OrganizationId == organizationId, token);
        var settings = JsonNode.Parse(portfolio.SettingsJson)!.AsObject();
        var month = FormatPeriod(period);
        if (settings["scoreTargetPeriods"]?[month] is not null) return;
        var hasRows = await _db.CollectionScoreValues.AnyAsync(x => x.OrganizationId == organizationId && x.PortfolioId == portfolioId
            && x.PortfolioType == type && x.ReportingPeriod == period, token);
        var useReferenceDefaults = UsesReferenceDefaults(portfolio.SettingsJson, period, hasRows);
        if (settings["scoreTargetPeriods"] is null) settings["scoreTargetPeriods"] = new JsonObject();
        settings["scoreTargetPeriods"]![month] = new JsonObject { ["useReferenceDefaults"] = useReferenceDefaults };
        portfolio.Update(portfolio.NameArabic, portfolio.NameEnglish, portfolio.CurrencyCode, portfolio.TargetAmount, settings.ToJsonString(), portfolio.IsActive);
    }

    private Task<bool> HasFrozenScoreAsync(Guid organizationId, string type, Guid portfolioId, DateOnly period, bool hasSavedRows, CancellationToken token) =>
        !_actEnabled || type != "ACT" || hasSavedRows ? Task.FromResult(false)
            : _db.ActScorePeriods.AnyAsync(x => x.OrganizationId == organizationId && x.PortfolioId == portfolioId && x.ReportingPeriod == period, token);
}
