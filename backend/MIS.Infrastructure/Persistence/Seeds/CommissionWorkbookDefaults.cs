using System.Text.Json;
using MIS.Domain.Entities;

namespace MIS.Infrastructure.Persistence.Seeds;

public static class CommissionWorkbookDefaults
{
    // Initial seed only. Runtime calculation always resolves persisted rule versions.
    public static CommissionRateVersion[] Read()
    {
        using var stream = typeof(CommissionWorkbookDefaults).Assembly.GetManifestResourceStream("CommissionWorkbook")!;
        using var json = JsonDocument.Parse(stream);
        var result = new List<CommissionRateVersion>(); var index = 1;
        CommissionRateVersion New(string kind)
        {
            var id = Guid.Parse($"c0000000-0000-0000-0000-{index++:D12}");
            return new() { Id = id, FamilyId = id, Kind = kind, From = new(2000, 1, 1) };
        }
        foreach (var row in json.RootElement.GetProperty("distribution").EnumerateArray())
        {
            var r = New("DISTRIBUTION"); r.Company = row[0].GetDecimal(); r.Collector = row[1].GetDecimal();
            r.Supervisor = row[2].GetDecimal(); r.Owner = row[3].GetDecimal(); r.Manager = row[4].GetDecimal(); result.Add(r);
        }
        foreach (var row in json.RootElement.GetProperty("banks").EnumerateArray())
        {
            var r = New("BANK"); r.Bucket = row.GetProperty("bucket").GetString()!.ToUpperInvariant();
            r.Company = row.GetProperty("company").GetDecimal();
            r.FlatTarget = row.GetProperty("flatTarget").ValueKind == JsonValueKind.Null ? null : row.GetProperty("flatTarget").GetDecimal(); result.Add(r);
        }
        var tax = New("TAX"); tax.Tax = json.RootElement.GetProperty("tax").GetDecimal(); result.Add(tax);
        return result.ToArray();
    }
}
