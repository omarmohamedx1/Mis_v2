using MIS.Application.DTOs.Collections;

namespace MIS.Application.Interfaces;

public interface IFinancialTargetsService
{
    Task<FinancialTargetDashboardDto> GetDashboardAsync(string period, CancellationToken token);
    Task<FinancialTargetDetailDto> GetTargetAsync(Guid organizationId, Guid portfolioId, string portfolioType, string period, CancellationToken token);
    Task<FinancialTargetDetailDto> SaveAsync(Guid organizationId, Guid portfolioId, string portfolioType, string period, SaveFinancialTargetRequest request, CancellationToken token);
    Task<FinancialTargetDetailDto> ReviewAsync(Guid organizationId, Guid portfolioId, string portfolioType, string period, FinancialTargetActionRequest request, CancellationToken token);
    Task<FinancialTargetDetailDto> ApproveAsync(Guid organizationId, Guid portfolioId, string portfolioType, string period, FinancialTargetActionRequest request, CancellationToken token);
    Task<FinancialTargetDetailDto> CloseAsync(Guid organizationId, Guid portfolioId, string portfolioType, string period, FinancialTargetActionRequest request, CancellationToken token);
}
