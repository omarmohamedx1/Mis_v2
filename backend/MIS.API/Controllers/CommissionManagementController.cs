using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MIS.API.Authorization;
using MIS.Application.DTOs.Accounting;
using MIS.Application.Interfaces;
using MIS.Domain.Entities;

namespace MIS.API.Controllers;

[ApiController]
[Route("api/accounting/commissions")]
[Authorize(Policy = AuthorizationPolicies.AccountingAccess)]
public sealed class CommissionManagementController(ICommissionManagementService service) : ControllerBase
{
    [HttpGet] public Task<CommissionPage> List([FromQuery] CommissionFilter filter, CancellationToken ct) => service.ListAsync(filter, ct);
    [HttpGet("{id:guid}")] public Task<CommissionView> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);
    [HttpGet("lookups")] public Task<object> Lookups(CancellationToken ct) => service.LookupsAsync(ct);
    [HttpGet("history/{id:guid}")] public Task<object[]> History(Guid id, CancellationToken ct) => service.HistoryAsync(id, ct);
    [HttpPost("preview")] public Task<CommissionPreview> Preview(CommissionInput input, CancellationToken ct) => service.PreviewAsync(input, ct);
    [HttpPost] public Task<CommissionView> Create(CommissionInput input, CancellationToken ct) => service.SaveAsync(null, input, ct);
    [HttpPut("{id:guid}")] public Task<CommissionView> Update(Guid id, CommissionInput input, CancellationToken ct) => service.SaveAsync(id, input, ct);
    [HttpPost("{id:guid}/action")] public Task<CommissionView> Action(Guid id, CommissionAction input, CancellationToken ct) => service.ActionAsync(id, input, ct);
    [HttpGet("rules")] public Task<CommissionRateVersion[]> Rules(CancellationToken ct) => service.RulesAsync(ct);
    [HttpGet("rules/distributions")] public Task<CommissionBankDistribution[]> BankDistributions(CancellationToken ct) => service.BankDistributionsAsync(ct);
    [HttpPost("rules")] public Task<CommissionRateVersion> SaveRule(CommissionRuleInput input, CancellationToken ct) => service.SaveRuleAsync(input, ct);
    [HttpDelete("rules/{id:guid}")] public async Task<IActionResult> DeleteRule(Guid id, CancellationToken ct) { await service.DeleteRuleAsync(id, ct); return NoContent(); }
    [HttpGet("advances")] public Task<CommissionAdvanceView[]> Advances([FromQuery] Guid? employeeId, CancellationToken ct) => service.AdvancesAsync(employeeId, ct);
    public sealed record ClassifyRequest(string Classification);
    [HttpPut("advances/{id:guid}/classification")] public async Task<IActionResult> Classify(Guid id, ClassifyRequest input, CancellationToken ct) { await service.ClassifyAdvanceAsync(id, input.Classification, ct); return NoContent(); }
    [HttpGet("recipients")] public Task<CommissionRecipient[]> Recipients(CancellationToken ct) => service.RecipientsAsync(ct);
    [HttpPost("recipients")] public Task<CommissionRecipient> Recipient(CommissionRecipient input, CancellationToken ct) => service.SaveRecipientAsync(input, ct);
    [HttpPost("automatic/preview")] public Task<CommissionAutomaticPreview> Automatic(CommissionAutomaticRequest input, CancellationToken ct) => service.AutomaticAsync(input, ct);
    [HttpPost("batch")] public Task<CommissionView[]> Batch(CommissionImportConfirm input, CancellationToken ct) => service.ImportConfirmAsync(input, ct);
    [HttpPost("import/preview")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<CommissionImportPreview> Import(IFormFile file, [FromForm] string category, [FromForm] int year, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream(); return await service.ImportPreviewAsync(stream, category, year, ct);
    }
    [HttpGet("export/{kind}")]
    public async Task<IActionResult> Export(string kind, [FromQuery] CommissionFilter filter, CancellationToken ct)
        => File(await service.ExportAsync(kind, filter, ct), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"MIS-Commissions-{kind}.xlsx");
    [HttpPost("import/errors")]
    public IActionResult Errors(CommissionImportPreview input)
    {
        using var wb = new XLWorkbook(); var sheet = wb.AddWorksheet("Errors"); sheet.Cell(1, 1).Value = "Row / السطر"; sheet.Cell(1, 2).Value = "Error / الخطأ";
        var index = 2; foreach (var row in input.Rows.Where(x => x.Errors.Length > 0 || x.Duplicate)) { sheet.Cell(index, 1).Value = row.Row; sheet.Cell(index, 2).Value = string.Join(" | ", row.Errors) + (row.Duplicate ? " Duplicate / مكرر" : ""); index++; }
        sheet.Columns().AdjustToContents(); using var stream = new MemoryStream(); wb.SaveAs(stream); return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Commission-import-errors.xlsx");
    }
}
