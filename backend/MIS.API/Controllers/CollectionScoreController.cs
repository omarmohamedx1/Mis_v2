using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MIS.API.Authorization;
using MIS.Application.DTOs.Collections;
using MIS.Application.Interfaces;

namespace MIS.API.Controllers;

[ApiController]
[Route("api/collections/score/organizations/{organizationId:guid}")]
[Authorize(Policy = AuthorizationPolicies.CollectionsAccess)]
public sealed class CollectionScoreController : ControllerBase
{
    private readonly ICollectionScoreService _score;

    public CollectionScoreController(ICollectionScoreService score) => _score = score;

    [HttpGet("/api/collections/score/organizations")]
    public Task<IReadOnlyCollection<CollectionScoreOrganizationDto>> Organizations(CancellationToken token) => _score.GetOrganizationsAsync(token);

    [HttpGet("portfolios")]
    public Task<IReadOnlyCollection<CollectionScorePortfolioDto>> AllPortfolios(Guid organizationId, CancellationToken token) =>
        _score.GetAllPortfoliosAsync(organizationId, token);

    [HttpPost("{portfolioType}/subdivisions/{subClassification}")]
    public Task<CollectionScorePortfolioDto> EnsureSubdivision(Guid organizationId, string portfolioType,
        string subClassification, CancellationToken token) =>
        _score.EnsureSubdivisionAsync(organizationId, portfolioType, subClassification, token);

    [HttpGet("{portfolioType}/portfolios/{portfolioId:guid}/source")]
    public Task<CollectionScoreSourceDto> Source(Guid organizationId, string portfolioType, Guid portfolioId,
        [FromQuery] string reportingPeriod, CancellationToken token) =>
        _score.GetSourceAsync(organizationId, portfolioType, portfolioId, reportingPeriod, token);

    [HttpPut("{portfolioType}/portfolios/{portfolioId:guid}/source")]
    [Authorize(Policy = AuthorizationPolicies.CollectionsConfigurationManage)]
    public Task SaveSource(Guid organizationId, string portfolioType, Guid portfolioId,
        SaveCollectionScoreSourceRequest request, CancellationToken token) =>
        _score.SaveSourceAsync(organizationId, portfolioType, portfolioId, request, token);

    [HttpGet("{portfolioType}/portfolios")]
    public Task<IReadOnlyCollection<CollectionScorePortfolioDto>> Portfolios(
        Guid organizationId, string portfolioType, CancellationToken token) =>
        _score.GetPortfoliosAsync(organizationId, portfolioType, token);

    [HttpGet("{portfolioType}/portfolios/{portfolioId:guid}")]
    public Task<CollectionScoreDashboardDto> Dashboard(
        Guid organizationId, string portfolioType, Guid portfolioId, [FromQuery] string? reportingPeriod, CancellationToken token) =>
        _score.GetDashboardAsync(organizationId, portfolioType, portfolioId, reportingPeriod, token);

    [HttpGet("{portfolioType}/portfolios/{portfolioId:guid}/periods")]
    public Task<CollectionScorePeriodsDto> Periods(Guid organizationId, string portfolioType, Guid portfolioId, CancellationToken token) =>
        _score.GetPeriodsAsync(organizationId, portfolioType, portfolioId, token);

    [HttpGet("{portfolioType}/portfolios/{portfolioId:guid}/summary")]
    public Task<CollectionScoreSummaryDto> Summary(
        Guid organizationId, string portfolioType, Guid portfolioId, [FromQuery] string? reportingPeriod, CancellationToken token) =>
        _score.GetSummaryAsync(organizationId, portfolioType, portfolioId, reportingPeriod, token);

    [HttpGet("{portfolioType}/portfolios/{portfolioId:guid}/history")]
    public Task<IReadOnlyCollection<CollectionScoreAuditDto>> History(
        Guid organizationId,
        string portfolioType,
        Guid portfolioId,
        [FromQuery] string reportingPeriod,
        [FromQuery] string? bucket,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken token = default) =>
        _score.GetHistoryAsync(organizationId, portfolioType, portfolioId, reportingPeriod, bucket, page, pageSize, token);

    [HttpPut("{portfolioType}/portfolios/{portfolioId:guid}/{bucket}")]
    [Authorize(Policy = AuthorizationPolicies.CollectionsConfigurationManage)]
    public Task<CollectionScoreBucketDto> SaveBucket(
        Guid organizationId,
        string portfolioType,
        Guid portfolioId,
        string bucket,
        SaveCollectionScoreBucketRequest request,
        CancellationToken token) =>
        _score.SaveBucketAsync(organizationId, portfolioType, portfolioId, bucket, request, token);
}
