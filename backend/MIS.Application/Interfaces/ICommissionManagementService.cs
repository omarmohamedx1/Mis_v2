using MIS.Application.DTOs.Accounting;
using MIS.Domain.Entities;

namespace MIS.Application.Interfaces;

public interface ICommissionManagementService
{
    Task<CommissionPage> ListAsync(CommissionFilter filter, CancellationToken ct);
    Task<CommissionView> GetAsync(Guid id, CancellationToken ct);
    Task<CommissionPreview> PreviewAsync(CommissionInput input, CancellationToken ct);
    Task<CommissionView> SaveAsync(Guid? id, CommissionInput input, CancellationToken ct);
    Task<CommissionView> ActionAsync(Guid id, CommissionAction input, CancellationToken ct);
    Task<CommissionRateVersion[]> RulesAsync(CancellationToken ct);
    Task<CommissionBankDistribution[]> BankDistributionsAsync(CancellationToken ct);
    Task<CommissionRateVersion> SaveRuleAsync(CommissionRuleInput input, CancellationToken ct);
    Task DeleteRuleAsync(Guid id, CancellationToken ct);
    Task<object> LookupsAsync(CancellationToken ct);
    Task<CommissionAdvanceView[]> AdvancesAsync(Guid? employeeId, CancellationToken ct);
    Task ClassifyAdvanceAsync(Guid id, string classification, CancellationToken ct);
    Task<CommissionRecipient[]> RecipientsAsync(CancellationToken ct);
    Task<CommissionRecipient> SaveRecipientAsync(CommissionRecipient input, CancellationToken ct);
    Task<CommissionAutomaticPreview> AutomaticAsync(CommissionAutomaticRequest input, CancellationToken ct);
    Task<CommissionImportPreview> ImportPreviewAsync(Stream stream, string category, int year, CancellationToken ct);
    Task<CommissionView[]> ImportConfirmAsync(CommissionImportConfirm input, CancellationToken ct);
    Task<byte[]> ExportAsync(string kind, CommissionFilter filter, CancellationToken ct);
    Task<object[]> HistoryAsync(Guid id, CancellationToken ct);
}
