using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MIS.API.Authorization;
using MIS.Application.DTOs.Collections;
using MIS.Application.Interfaces;

namespace MIS.API.Controllers;

[ApiController]
[Route("api/collections/score/targets/financial")]
[Authorize(Policy = AuthorizationPolicies.CollectionsAccess)]
public sealed class CollectionFinancialTargetsController(IFinancialTargetsService targets) : ControllerBase
{
    [HttpGet]
    public Task<FinancialTargetDashboardDto> Dashboard([FromQuery] string period, CancellationToken token) =>
        targets.GetDashboardAsync(period, token);

    [HttpGet("{organizationId:guid}/{portfolioType}/{portfolioId:guid}/{period}")]
    public Task<FinancialTargetDetailDto> Get(Guid organizationId, string portfolioType, Guid portfolioId, string period, CancellationToken token) =>
        targets.GetTargetAsync(organizationId, portfolioId, portfolioType, period, token);

    [HttpPut("{organizationId:guid}/{portfolioType}/{portfolioId:guid}/{period}")]
    [Authorize(Policy = AuthorizationPolicies.CollectionsConfigurationManage)]
    public Task<FinancialTargetDetailDto> Save(Guid organizationId, string portfolioType, Guid portfolioId, string period,
        SaveFinancialTargetRequest request, CancellationToken token) =>
        targets.SaveAsync(organizationId, portfolioId, portfolioType, period, request, token);

    [HttpPost("{organizationId:guid}/{portfolioType}/{portfolioId:guid}/{period}/review")]
    public Task<FinancialTargetDetailDto> Review(Guid organizationId, string portfolioType, Guid portfolioId, string period,
        FinancialTargetActionRequest request, CancellationToken token) =>
        targets.ReviewAsync(organizationId, portfolioId, portfolioType, period, request, token);

    [HttpPost("{organizationId:guid}/{portfolioType}/{portfolioId:guid}/{period}/approve")]
    public Task<FinancialTargetDetailDto> Approve(Guid organizationId, string portfolioType, Guid portfolioId, string period,
        FinancialTargetActionRequest request, CancellationToken token) =>
        targets.ApproveAsync(organizationId, portfolioId, portfolioType, period, request, token);

    [HttpPost("{organizationId:guid}/{portfolioType}/{portfolioId:guid}/{period}/close")]
    [Authorize(Policy = AuthorizationPolicies.FinancePeriodClose)]
    public Task<FinancialTargetDetailDto> Close(Guid organizationId, string portfolioType, Guid portfolioId, string period,
        FinancialTargetActionRequest request, CancellationToken token) =>
        targets.CloseAsync(organizationId, portfolioId, portfolioType, period, request, token);
}
