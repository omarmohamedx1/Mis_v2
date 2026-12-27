using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MIS.Application.Common;
using MIS.Application.DTOs.Collections;
using MIS.Application.Interfaces;
using MIS.Application.Scoring;
using MIS.Domain.Constants;
using MIS.Domain.Entities;
using Npgsql;

namespace MIS.Infrastructure.Services;

public sealed partial class CollectionScoreService : IFinancialTargetsService
{
    private static readonly IReadOnlyDictionary<int, string[]> FinancialTargetSegments = new Dictionary<int, string[]>
    {
        [1] = ["STAB", "NORM", "FWD"],
        [2] = ["STAB", "BWD", "NORM", "FWD"],
        [3] = ["STAB", "BWD", "NORM", "FWD"],
        [4] = ["STAB", "BWD", "NORM", "FWD"],
        [5] = ["STAB", "BWD", "NORM", "FWD"],
        [6] = ["MORE"],
    };
    private static readonly JsonSerializerOptions FinancialTargetJson = new(JsonSerializerDefaults.Web);

    public async Task<FinancialTargetDashboardDto> GetDashboardAsync(string period, CancellationToken token)
    {
        var month = TargetPeriod(period);
        var organizations = await AccessibleOrganizations()
            .Where(x => x.OrganizationType == CollectionsValues.OrganizationTypes.Bank ||
                        x.OrganizationType == CollectionsValues.OrganizationTypes.ConsumerFinance ||
                        x.OrganizationType == CollectionsValues.OrganizationTypes.FinancialInstitution)
            .OrderBy(x => x.NameEnglish).ToArrayAsync(token);
        var rows = new List<FinancialTargetPortfolioDto>();
        var portfolioCounts = new Dictionary<Guid, int>();
        foreach (var organization in organizations)
        {
            var portfolios = await AccessiblePortfolios(organization.Id, null)
                .OrderBy(x => x.PrimaryClassification).ThenBy(x => x.SubClassification).ThenBy(x => x.NameEnglish)
                .ToArrayAsync(token);
            portfolioCounts[organization.Id] = portfolios.Length;
            foreach (var portfolio in portfolios)
            {
                var type = portfolio.PrimaryClassification ?? "GENERAL";
                rows.Add(await BuildFinancialTargetPortfolio(organization, portfolio, type, month, token));
            }
        }

        var known = rows.Where(x => x.SourceAvailable && x.Status is "APPROVED" or "CLOSED").ToArray();
        var singleCurrency = known.Select(x => x.CurrencyCode).Distinct(StringComparer.OrdinalIgnoreCase).Count() <= 1;
        var arrears = singleCurrency ? CollectionFinancialTargetCalculator.SumKnown(known.Select(x => x.Arrears)) : null;
        var target = singleCurrency ? CollectionFinancialTargetCalculator.SumKnown(known.Select(x => x.TargetAmount)) : null;
        var achieved = singleCurrency ? CollectionFinancialTargetCalculator.SumKnown(known.Select(x => x.Achieved)) : null;
        decimal? remaining = target.HasValue && achieved.HasValue ? Math.Max(0m, target.Value - achieved.Value) : null;
        decimal? achievement = target is > 0 && achieved.HasValue ? achieved.Value / target.Value * 100m : null;
        var organizationDtos = organizations.Select(organization => new FinancialTargetOrganizationDto(
            organization.Id, organization.NameArabic, organization.NameEnglish, organization.OrganizationType,
            string.IsNullOrWhiteSpace(organization.LogoStorageKey) ? null : CollectionsBrandingService.LogoUrl(organization.Id),
            portfolioCounts.GetValueOrDefault(organization.Id))).ToArray();
        return new(FormatPeriod(month),
            organizations.Count(x => x.OrganizationType == CollectionsValues.OrganizationTypes.Bank),
            organizations.Count(x => x.OrganizationType != CollectionsValues.OrganizationTypes.Bank),
            arrears, target, achieved, remaining, achievement, rows, organizationDtos);
    }

    public async Task<FinancialTargetDetailDto> GetTargetAsync(Guid organizationId, Guid portfolioId, string portfolioType,
        string period, CancellationToken token)
    {
        var month = await RequireFinancialTargetScope(organizationId, portfolioId, portfolioType, period, token);
        var organization = await RequireOrganizationAsync(organizationId, token);
        var portfolio = await RequirePortfolioAsync(organizationId, portfolioType, portfolioId, token);
        var snapshot = await BuildFinancialTargetPortfolio(organization, portfolio, portfolioType, month, token);
        var row = await FinancialTargetQuery(organizationId, portfolioId, portfolioType, month).AsNoTracking()
            .SingleOrDefaultAsync(token);
        var history = row is null ? [] : await _db.CollectionFinancialTargetAudits.AsNoTracking()
            .Where(x => x.ConfigurationId == row.Id).OrderByDescending(x => x.OccurredAt).Take(100)
            .Select(x => new FinancialTargetAuditDto(x.Id, x.Action, x.Status, x.ActorId, x.OccurredAt,
                x.Reason, x.BeforeJson, x.AfterJson)).ToArrayAsync(token);
        return new(snapshot, CanEdit(), CanApproveTargets(), CanCloseFinancialTargets(),
            history);
    }

    public async Task<FinancialTargetDetailDto> SaveAsync(Guid organizationId, Guid portfolioId, string portfolioType,
        string period, SaveFinancialTargetRequest request, CancellationToken token)
    {
        EnsureCanEdit();
        var month = await RequireFinancialTargetScope(organizationId, portfolioId, portfolioType, period, token);
        ValidateFinancialTargetReason(request.Reason);
        ValidateFinancialTargetRates(request.Rates);
        var row = await FinancialTargetQuery(organizationId, portfolioId, portfolioType, month).SingleOrDefaultAsync(token);
        var now = DateTimeOffset.UtcNow;
        var json = JsonSerializer.Serialize(request.Rates.ToDictionary(x => x.Segment, x => x.TargetPercent, StringComparer.Ordinal), FinancialTargetJson);
        var action = "CREATE";
        string? before = null;
        if (row is null)
        {
            if (request.ExpectedVersion is not null) throw new HrConflictException("TARGETS_STALE");
            row = new(organizationId, portfolioId, portfolioType, month, json, _user.UserId, request.Reason, now);
            _db.CollectionFinancialTargets.Add(row);
        }
        else
        {
            RequireFinancialTargetVersion(row, request.ExpectedVersion);
            before = row.PercentagesJson; action = "EDIT";
            row.Edit(json, _user.UserId, request.Reason, now);
        }
        await PersistFinancialTarget(row, action, before, request.Reason, now, token);
        return await GetTargetAsync(organizationId, portfolioId, portfolioType, period, token);
    }

    public Task<FinancialTargetDetailDto> ReviewAsync(Guid org, Guid portfolio, string type, string period,
        FinancialTargetActionRequest request, CancellationToken token) =>
        ChangeFinancialTargetStatus(org, portfolio, type, period, request, "REVIEW", token);

    public Task<FinancialTargetDetailDto> ApproveAsync(Guid org, Guid portfolio, string type, string period,
        FinancialTargetActionRequest request, CancellationToken token) =>
        ChangeFinancialTargetStatus(org, portfolio, type, period, request, "APPROVE", token);

    public async Task<FinancialTargetDetailDto> CloseAsync(Guid org, Guid portfolio, string type, string period,
        FinancialTargetActionRequest request, CancellationToken token)
    {
        if (!CanCloseFinancialTargets())
            throw new HrForbiddenException("FINANCIAL_TARGET_CLOSE_FORBIDDEN");
        return await ChangeFinancialTargetStatus(org, portfolio, type, period, request, "CLOSE", token);
    }

    private async Task<FinancialTargetDetailDto> ChangeFinancialTargetStatus(Guid org, Guid portfolio, string type,
        string period, FinancialTargetActionRequest request, string action, CancellationToken token)
    {
        if (action != "CLOSE" && !CanApproveTargets()) throw new HrForbiddenException("TARGETS_REVIEW_FORBIDDEN");
        ValidateFinancialTargetReason(request.Reason);
        var month = await RequireFinancialTargetScope(org, portfolio, type, period, token);
        var row = await FinancialTargetQuery(org, portfolio, type, month).SingleOrDefaultAsync(token)
            ?? throw new HrNotFoundException("TARGETS_MISSING");
        if (action == "CLOSE")
        {
            if (row.Status != "APPROVED" || row.Version != request.ExpectedVersion)
                throw new HrConflictException(row.Status == "APPROVED" ? "TARGETS_STALE" : "TARGETS_APPROVAL_REQUIRED");
        }
        else RequireFinancialTargetVersion(row, request.ExpectedVersion);
        if (action == "APPROVE")
        {
            var rates = JsonSerializer.Deserialize<Dictionary<string, decimal?>>(row.PercentagesJson, FinancialTargetJson)
                ?? throw new HrValidationException("TARGETS_VALUES_REQUIRED");
            var expected = FinancialTargetSegments.SelectMany(pair => pair.Value.Select(category => $"BKT{pair.Key}/{category}"))
                .ToHashSet(StringComparer.Ordinal);
            if (rates.Count != expected.Count || !rates.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(expected) ||
                rates.Values.Any(value => value is null))
                throw new HrValidationException("TARGETS_RATES_INCOMPLETE");
        }
        var before = row.PercentagesJson;
        var now = DateTimeOffset.UtcNow;
        try
        {
            if (action == "REVIEW") row.Review(_user.UserId, request.Reason, now);
            else if (action == "APPROVE") row.Approve(_user.UserId, request.Reason, now);
            else row.Close(_user.UserId, request.Reason, now);
        }
        catch (InvalidOperationException exception) { throw new HrConflictException(exception.Message); }
        await PersistFinancialTarget(row, action, before, request.Reason, now, token);
        return await GetTargetAsync(org, portfolio, type, period, token);
    }

    private async Task<FinancialTargetPortfolioDto> BuildFinancialTargetPortfolio(ClientOrganization organization,
        CollectionPortfolio portfolio, string type, DateOnly month, CancellationToken token)
    {
        var target = await FinancialTargetQuery(organization.Id, portfolio.Id, type, month)
            .AsNoTracking().SingleOrDefaultAsync(token);
        var rates = target is null ? new Dictionary<string, decimal?>(StringComparer.Ordinal)
            : JsonSerializer.Deserialize<Dictionary<string, decimal?>>(target.PercentagesJson, FinancialTargetJson)
                ?? throw new HrValidationException("TARGETS_VALUES_REQUIRED");
        var source = await LoadSourceAsync(organization.Id, portfolio.Id, portfolio.SettingsJson, month, token);
        var hasSource = source.Available && source.Cases.Length > 0 && source.Cases.All(x =>
            x.Bucket is >= 1 and <= 6 && x.Balance.HasValue && x.Paid.HasValue &&
            (x.Bucket == 6 || (x.Bucket == 1
                ? x.Movement is "STAB" or "NORM" or "FWD"
                : x.Movement is "STAB" or "BWD" or "NORM" or "FWD")));
        var details = new List<FinancialTargetSegmentDto>();
        foreach (var (bucket, categories) in FinancialTargetSegments)
        foreach (var category in categories)
        {
            var key = $"BKT{bucket}/{category}";
            var cases = source.Cases.Where(x => x.Bucket == bucket &&
                (bucket == 6 ? category == "MORE" : x.Movement == category)).ToArray();
            var arrears = hasSource && cases.All(x => x.Balance.HasValue)
                ? cases.Sum(x => x.Balance!.Value) : (decimal?)null;
            var achieved = hasSource && cases.All(x => x.Paid.HasValue)
                ? cases.Sum(x => x.Paid!.Value) : (decimal?)null;
            var result = CollectionFinancialTargetCalculator.Calculate(new(key, arrears, achieved,
                rates.GetValueOrDefault(key)));
            details.Add(new(key, category switch
            {
                "STAB" => "Stable",
                "BWD" => "Backward movement",
                "NORM" => "Normalization",
                "FWD" => "Forward movement",
                _ => "MORE dues",
            }, category switch
            {
                "STAB" => "مستقر",
                "BWD" => "الرجوع لفئة أقل",
                "NORM" => "انتظام",
                "FWD" => "الانتقال لفئة أعلى",
                _ => "مستحقات",
            }, result.Arrears, result.TargetPercent, result.TargetAmount, result.Achieved,
                result.Remaining, result.AchievementPercent));
        }

        var all = details.ToArray();
        var totalArrears = hasSource ? CollectionFinancialTargetCalculator.SumKnown(all.Select(x => x.Arrears)) : null;
        var totalTarget = hasSource ? CollectionFinancialTargetCalculator.SumKnown(all.Select(x => x.TargetAmount)) : null;
        var totalAchieved = hasSource ? CollectionFinancialTargetCalculator.SumKnown(all.Select(x => x.Achieved)) : null;
        decimal? remaining = totalTarget.HasValue && totalAchieved.HasValue ? Math.Max(0m, totalTarget.Value - totalAchieved.Value) : null;
        decimal? achievement = totalTarget is > 0 && totalAchieved.HasValue ? totalAchieved.Value / totalTarget.Value * 100m : null;
        var issues = hasSource ? Array.Empty<string>() : new[] { source.Available ? "SOURCE_INCOMPLETE" : "SOURCE_MISSING" };
        return new(organization.Id, organization.NameArabic, organization.NameEnglish, organization.OrganizationType,
            string.IsNullOrWhiteSpace(organization.LogoStorageKey) ? null : CollectionsBrandingService.LogoUrl(organization.Id),
            portfolio.Id, portfolio.Code, portfolio.NameArabic, portfolio.NameEnglish, type,
            portfolio.SubClassification, portfolio.CurrencyCode, target?.Status ?? "MISSING", target?.Version,
            hasSource, issues, totalArrears, totalTarget, totalAchieved, remaining,
            achievement, all);
    }

    private IQueryable<CollectionFinancialTarget> FinancialTargetQuery(Guid org, Guid portfolio, string type, DateOnly month) =>
        _db.CollectionFinancialTargets.Where(x => x.OrganizationId == org && x.PortfolioId == portfolio &&
            x.PortfolioType == type && x.ReportingPeriod == month);

    private async Task<DateOnly> RequireFinancialTargetScope(Guid org, Guid portfolio, string type, string period, CancellationToken token)
    {
        var month = TargetPeriod(period);
        _ = await RequireOrganizationAsync(org, token);
        _ = await RequirePortfolioAsync(org, type, portfolio, token);
        return month;
    }

    private static DateOnly TargetPeriod(string period)
    {
        if (string.IsNullOrWhiteSpace(period) || !DateOnly.TryParseExact(period, "yyyy-MM",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var month) || month.Year is < 1900 or > 9998)
            throw new HrValidationException("TARGETS_PERIOD_INVALID");
        return month;
    }

    private static void ValidateFinancialTargetRates(IReadOnlyList<FinancialTargetRateDto> rates)
    {
        if (rates.Count == 0 || rates.Any(x => string.IsNullOrWhiteSpace(x.Segment) || x.Segment.Length > 32 ||
            x.TargetPercent is < 0 or > 100 || (x.TargetPercent.HasValue &&
            decimal.Round(x.TargetPercent.Value, 4) != x.TargetPercent.Value)) ||
            rates.Select(x => x.Segment).Distinct(StringComparer.Ordinal).Count() != rates.Count)
            throw new HrValidationException("TARGETS_RATES_INVALID");
    }

    private static void ValidateFinancialTargetReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new HrValidationException("TARGETS_REASON_REQUIRED");
    }

    private static void RequireFinancialTargetVersion(CollectionFinancialTarget row, Guid? version)
    {
        if (row.Status is "APPROVED" or "CLOSED") throw new HrConflictException("TARGETS_IMMUTABLE");
        if (version is null || version != row.Version) throw new HrConflictException("TARGETS_STALE");
    }

    private bool CanCloseFinancialTargets() => HasRole(SystemRoleNames.Admin) ||
        HasPermission(SystemPermissionCodes.FinancePeriodClose) || HasPermission("accounting.approve");

    private async Task PersistFinancialTarget(CollectionFinancialTarget row, string action, string? before,
        string reason, DateTimeOffset now, CancellationToken token)
    {
        _db.CollectionFinancialTargetAudits.Add(new(row, action, before, _user.UserId, reason, now));
        try { await _db.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException) { throw new HrConflictException("TARGETS_STALE"); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw new HrConflictException("TARGETS_ALREADY_EXISTS"); }
    }
}
