using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MIS.Application.Common;
using MIS.Application.DTOs.Accounting;

namespace MIS.Infrastructure.Services;

public sealed partial class CommissionManagementService
{
    internal static readonly string[] ArabicHeaders = ["التاريخ", "الاسم", "وظيفة", "البنك", "الشهر", "%", "BKt", "Flat - Target", "مبلغ التحصيل", "نسبة العمولة", "العمولة", "المكافاه", "السلف", "خصم", "2%", "صافى العمولة"];
    internal static readonly string[] EnglishHeaders = ["Date", "Name", "Job Title", "Bank", "Month", "Comm Company", "Bucket", "Flat - Target", "Collection Amount", "Commission Rate", "Commission Amount", "Bonus", "Commission Advances", "Deduction", "Tax", "Net Commission"];
    private static string Normalize(string value) => string.Concat(value.Trim().ToLowerInvariant().Where(c => !char.IsWhiteSpace(c))).Replace('أ', 'ا').Replace('إ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه');
    private static decimal? Number(IXLCell cell, bool percentage = false)
    {
        if (cell.IsEmpty()) return null;
        // Cached values only; never evaluate the original circular O2 formula.
        var text = (cell.HasFormula ? cell.CachedValue.ToString(CultureInfo.InvariantCulture) : cell.Value.ToString(CultureInfo.InvariantCulture)).Trim();
        if (text.Length == 0) return null;
        var literalPercent = text.EndsWith('%'); text = text.TrimEnd('%').Replace(",", "");
        if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) throw new HrValidationException("قيمة رقمية غير صحيحة / Invalid numeric cell " + cell.Address);
        var percentageCell = cell.Style.NumberFormat.Format.Contains('%') || cell.Style.NumberFormat.NumberFormatId is 9 or 10;
        return percentage ? decimal.Round(value * (!literalPercent && percentageCell ? 100m : 1m), 5, MidpointRounding.AwayFromZero) : decimal.Round(value, 6, MidpointRounding.AwayFromZero);
    }
    private static string ImportKey(CommissionInput x) => Hash(new { x.EmployeeId, x.BankId, x.Category, x.Date, x.Year, x.Month, x.Lines, x.Bonus, x.Deduction, x.Advances });
    private static XLWorkbook ReadImportWorkbook(Stream stream)
    {
        try { return new XLWorkbook(stream); }
        catch (Exception e) when (e is IOException or ArgumentException or FormatException or System.Xml.XmlException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        { throw new HrValidationException("ملف Excel غير صالح أو تالف / Invalid or damaged Excel workbook"); }
    }
    public async Task<CommissionImportPreview> ImportPreviewAsync(Stream stream, string category, int year, CancellationToken ct)
    {
        Manage(); Require(Categories.Contains(category) && year is >= 2000 and <= 2100, "اختر الفئة وسنة العمولة", "Choose a commission category and year");
        using var bytes = new MemoryStream(); await stream.CopyToAsync(bytes, ct);
        Require(bytes.Length <= 10 * 1024 * 1024, "حجم الملف يتجاوز 10 ميجابايت", "Workbook exceeds 10 MB");
        var fileHash = Convert.ToHexString(SHA256.HashData(bytes.ToArray())); bytes.Position = 0;
        using var workbook = ReadImportWorkbook(bytes);
        var sheet = workbook.Worksheets.FirstOrDefault(x => Normalize(x.Name) == Normalize("حساب العمولات") || x.Name == "Commissions") ?? workbook.Worksheet(1);
        var end = sheet.LastRowUsed()?.RowNumber() ?? 0;
        int[] required = [1, 2, 4, 5, 7, 9];
        var aliases = ArabicHeaders.Concat(EnglishHeaders).Select((label, index) => (Label: Normalize(label), Column: index % 16 + 1))
            .GroupBy(item => item.Label).ToDictionary(group => group.Key, group => group.First().Column);
        var header = Enumerable.Range(1, Math.Min(end, 25)).Select(number => new
        {
            Number = number,
            Columns = sheet.Row(number).CellsUsed()
                .Where(cell => !cell.HasFormula && cell.DataType == XLDataType.Text)
                .Select(cell => (Position: cell.Address.ColumnNumber, Field: aliases.GetValueOrDefault(Normalize(cell.GetString()))))
                .Where(cell => cell.Field > 0)
                .ToLookup(cell => cell.Field, cell => cell.Position)
        }).FirstOrDefault(row => required.All(row.Columns.Contains));
        if (header is null) throw new HrValidationException("الأعمدة المطلوبة هي التاريخ والاسم والبنك والشهر وBKT ومبلغ التحصيل / Required columns: Date, Name, Bank, Month, Bucket, Collection Amount");
        Require(header.Columns.All(column => column.Count() == 1), "يوجد عنوان عمود متكرر في ملف العمولات", "The commission workbook contains duplicate recognized headers");
        Require(end - header.Number <= 5001, "حد الاستيراد 5000 سطر", "Import is limited to 5,000 rows");
        IXLCell? Cell(int row, int field) => header.Columns.Contains(field) ? sheet.Cell(row, header.Columns[field].Single()) : null;
        decimal? Amount(int row, int field, bool percentage = false) =>
            Cell(row, field) is { } cell ? Number(cell, percentage) : null;
        var employees = await db.Employees.AsNoTracking().ToArrayAsync(ct); var banks = await db.CollectionClientOrganizations.AsNoTracking().ToArrayAsync(ct);
        var result = new List<CommissionImportRow>(); var groupRows = new List<int>();
        string name = "", bankName = ""; DateOnly? date = null; int month = 0;
        async Task Flush()
        {
            if (groupRows.Count == 0) return;
            var first = groupRows[0]; var errors = new List<string>(); CommissionInput? input = null; CommissionPreview? preview = null; bool duplicate = false; decimal advanceAmount = 0;
            try
            {
                var identity = name.Split('|')[0].Trim();
                var matches = employees.Where(x => Normalize(x.EmployeeNumber) == Normalize(identity) || Normalize(x.FullName) == Normalize(name) || Normalize(x.FullNameArabic ?? "") == Normalize(name) || Normalize(x.FullNameEnglish ?? "") == Normalize(name)).ToArray();
                Require(matches.Length == 1, "اسم الموظف غير موجود أو مكرر؛ استخدم كود الموظف", "Employee identity is missing or ambiguous; use the employee code");
                var bankMatches = banks.Where(x => Normalize(x.Code) == Normalize(bankName) || Normalize(x.NameArabic) == Normalize(bankName) || Normalize(x.NameEnglish) == Normalize(bankName)).ToArray();
                Require(bankMatches.Length == 1 && date.HasValue && month is >= 1 and <= 12, "البنك أو التاريخ أو الشهر غير صحيح", "Invalid bank, date or commission month");
                decimal Adjustment(int col)
                {
                    var amounts = groupRows.Select(r => Amount(r, col) ?? 0).Where(x => x != 0).ToArray();
                    Require(amounts.Length <= 1, "التسويات تتكرر عبر سطور BKT؛ ضع القيمة مرة واحدة", "Adjustments must appear once per employee group, not on multiple BKT lines");
                    return amounts.SingleOrDefault();
                }
                advanceAmount = Adjustment(13);
                if (advanceAmount != 0) errors.Add("السلف المستوردة تحتاج ربطًا بسلفة عمولة محددة / Link the imported deduction to an explicitly classified commission advance");
                var lines = groupRows.Select(r => new CommissionLineInput(Cell(r, 7)!.GetString().Trim(), Amount(r, 9) ?? 0)).ToArray();
                input = new(Guid.NewGuid(), matches[0].Id, bankMatches[0].Id, category, date!.Value, year, month, lines, Adjustment(12), Adjustment(14));
                preview = await PreviewAsync(input, ct); input = input with { PreviewHash = preview.Hash };
                for (var i = 0; i < groupRows.Count; i++)
                {
                    var r = groupRows[i]; var line = preview.Lines[i];
                    foreach (var pair in new[] { (6, (decimal?)line.Company), (8, line.FlatTarget), (10, (decimal?)line.Rate) })
                    {
                        var supplied = Amount(r, pair.Item1, true);
                        if (supplied.HasValue && supplied != pair.Item2) errors.Add($"{r}: النسبة تختلف عن القاعدة / Percentage differs from the effective rule (column {pair.Item1})");
                    }
                    var suppliedGross = Amount(r, 11);
                    if (suppliedGross.HasValue && Math.Abs(suppliedGross.Value - line.Gross) > .01m) errors.Add($"{r}: مبلغ العمولة مختلف / Commission amount differs from recalculation");
                }
                foreach (var (col, expected) in new[] { (15, preview.Tax), (16, preview.Net - advanceAmount) })
                {
                    var supplied = groupRows.Select(r => Amount(r, col)).Where(x => x.HasValue).ToArray();
                    if (supplied.Length > 0 && Math.Abs(supplied.Sum(x => x!.Value) - expected) > .02m)
                        errors.Add($"{first}: الإجمالي مختلف / Group total differs from recalculation (column {col})");
                }
                var key = ImportKey(input);
                duplicate = await db.CommissionRecords.AnyAsync(x => x.ImportKey == key || x.Status != "CANCELLED" && x.EmployeeId == input.EmployeeId && x.BankId == input.BankId && x.Year == year && x.Month == month && x.Category == category, ct);
            }
            catch (Exception e) when (e is HrValidationException or ArgumentException or FormatException) { errors.Add(e.Message); }
            result.Add(new(first, input, preview, errors.ToArray(), duplicate, advanceAmount)); groupRows.Clear();
        }
        for (var row = header.Number + 1; row <= end; row++)
        {
            var amountCell = Cell(row, 9)!;
            var nameCell = Cell(row, 2)!;
            if (Normalize(nameCell.GetString()) is "total" or "الاجمالي") { await Flush(); continue; }
            if (amountCell.HasFormula && amountCell.FormulaA1.Contains("SUM(", StringComparison.OrdinalIgnoreCase)) { await Flush(); continue; }
            if (amountCell.IsEmpty()) continue; // Blank/template and explanatory rows have no collection amount.
            if (!nameCell.IsEmpty())
            {
                await Flush(); name = nameCell.GetString().Trim(); bankName = Cell(row, 4)!.GetString().Trim();
                var dateCell = Cell(row, 1)!;
                date = dateCell.TryGetValue<DateTime>(out var d) ? DateOnly.FromDateTime(d) : DateOnly.TryParse(dateCell.GetString(), CultureInfo.GetCultureInfo("en-GB"), DateTimeStyles.None, out var parsed) ? parsed : null;
                month = int.TryParse(Cell(row, 5)!.GetString(), out var m) ? m : 0;
            }
            groupRows.Add(row);
        }
        await Flush();
        var seen = new HashSet<string>();
        result = result.Select(row => row.Input == null ? row : row with { Duplicate = row.Duplicate || !seen.Add($"{row.Input.EmployeeId}:{row.Input.BankId}:{row.Input.Category}:{row.Input.Year}:{row.Input.Month}") }).ToList();
        return new(result.ToArray(), fileHash);
    }

    public async Task<CommissionView[]> ImportConfirmAsync(CommissionImportConfirm input, CancellationToken ct)
    {
        Manage(); Require(input.Inputs is { Length: > 0 and <= 200 }, "حد الدفعة 200 سجل", "A batch must contain 1–200 records");
        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null; await Lock(ct);
        var results = new List<CommissionView>();
        foreach (var request in input.Inputs)
        {
            var importing = input.ImportKeys.Length > 0; var key = ImportKey(request);
            Require(!importing || !await db.CommissionRecords.AnyAsync(x => x.ImportKey == key, ct), "سبق استيراد هذا السجل", "This commission has already been imported");
            var saved = await SaveAsync(null, request, ct); results.Add(saved);
            if (importing) { var row = await db.CommissionRecords.SingleAsync(x => x.Id == saved.Id, ct); row.ImportKey = key; Audit("CommissionImported", row.Id, null, new { key }); }
        }
        await db.SaveChangesAsync(ct); if (tx != null) await tx.CommitAsync(ct); return results.ToArray();
    }

    internal static byte[] WorkbookBytes(XLWorkbook workbook)
    {
        using var stream = new MemoryStream(); workbook.SaveAs(stream); return stream.ToArray();
    }
    private static void Style(IXLWorksheet sheet, int columns, bool ar)
    {
        sheet.RightToLeft = ar; sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, 1, columns).Style.Fill.BackgroundColor = XLColor.FromHtml("102D4F"); sheet.Range(1, 1, 1, columns).Style.Font.FontColor = XLColor.White;
        sheet.Row(1).Style.Font.Bold = true; sheet.Columns().Width = 20; sheet.Column(2).Width = 32;
        sheet.RangeUsed()?.SetAutoFilter();
    }
    public async Task<byte[]> ExportAsync(string kind, CommissionFilter filter, CancellationToken ct)
    {
        Access(); Dates(filter.From, filter.To); var ar = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";
        using var workbook = new XLWorkbook(); var sheet = workbook.AddWorksheet(kind == "template" ? "Commissions" : "Report");
        if (kind is "rules" or "banks")
        {
            var headers = ar ? new[] { "النوع", "البنك", "BKT", "نسبة الشركة", "المحصل", "المشرف", "Owner", "مدير التحصيل", "Flat - Target", "الضريبة", "من", "إلى", "مفعلة", "النسخة" } : new[] { "Kind", "Bank", "BKT", "Comm Company", "Comm Coll", "Comm Supervisor", "Comm Owner", "Collection Manager", "Flat - Target", "Tax", "From", "To", "Active", "Version" };
            for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
            var rules = (await RulesAsync(ct)).Where(x => (kind == "banks" ? x.Kind == "BANK" : x.Kind != "BANK") && x.From <= filter.To && (x.To == null || x.To >= filter.From) && (filter.BankId == null || x.BankId == null || x.BankId == filter.BankId)).ToArray(); var r = 2;
            var bankNames = await db.CollectionClientOrganizations.ToDictionaryAsync(x => x.Id, x => ar ? x.NameArabic : x.NameEnglish, ct);
            foreach (var rule in rules)
            {
                sheet.Cell(r, 1).Value = rule.Kind; sheet.Cell(r, 2).Value = rule.BankId.HasValue ? bankNames.GetValueOrDefault(rule.BankId.Value, "") : ar ? "افتراضي" : "Default"; sheet.Cell(r, 3).Value = rule.Bucket;
                decimal?[] rates = [rule.Company, rule.Collector, rule.Supervisor, rule.Owner, rule.Manager, rule.FlatTarget, rule.Tax];
                for (var i = 0; i < rates.Length; i++) if (rates[i].HasValue) { sheet.Cell(r, i + 4).Value = rates[i]!.Value / 100m; sheet.Cell(r, i + 4).Style.NumberFormat.Format = "0.00000%"; }
                sheet.Cell(r, 11).Value = rule.From.ToDateTime(TimeOnly.MinValue); if (rule.To.HasValue) sheet.Cell(r, 12).Value = rule.To.Value.ToDateTime(TimeOnly.MinValue);
                sheet.Cell(r, 13).Value = rule.Active; sheet.Cell(r, 14).Value = rule.Version; r++;
            }
            Style(sheet, 14, ar); return WorkbookBytes(workbook);
        }
        var titles = ar ? ArabicHeaders : EnglishHeaders;
        for (var i = 0; i < titles.Length; i++) sheet.Cell(1, i + 1).Value = titles[i];
        foreach (var col in new[] { 6, 8, 10 }) sheet.Column(col).Style.NumberFormat.Format = "0.00000%";
        foreach (var col in new[] { 9, 11, 12, 13, 14, 15, 16 }) sheet.Column(col).Style.NumberFormat.Format = "#,##0.00";
        sheet.Column(1).Style.DateFormat.Format = "dd/mm/yyyy";
        if (kind == "template")
        {
            var instructions = workbook.AddWorksheet("Instructions"); instructions.Cell(1, 1).Value = ar ? "أدخل كود الموظف، البنك، التاريخ، الشهر، BKT ومبلغ التحصيل. السنة والفئة من شاشة الاستيراد. ضع التسويات مرة واحدة. راجع المعاينة؛ السلف تحتاج ربطًا صريحًا." : "Enter employee code, bank, date, month, BKT and collection amount. Year and category come from import selection. Enter group adjustments once. Review preview; advances require explicit links.";
            instructions.Cell(2, 1).Value = "Tax rate";
            var tax = (await EffectiveRules(filter.From, ct)).Where(x => x.Kind == "TAX" && x.BankId == null).SingleOrDefault();
            Require(tax != null, "إعداد الضريبة غير متاح للفترة", "Tax rule is missing for the selected period"); instructions.Cell(2, 2).Value = tax!.Tax / 100m; instructions.Cell(2, 2).Style.NumberFormat.Format = "0.00000%";
            for (var row = 2; row <= 101; row++)
            {
                sheet.Cell(row, 11).FormulaA1 = $"IF(OR(I{row}=\"\",J{row}=\"\"),\"\",ROUND(I{row}*J{row},2))";
                sheet.Cell(row, 15).FormulaA1 = $"IF(K{row}=\"\",\"\",ROUND(K{row}*Instructions!$B$2,2))";
                sheet.Cell(row, 16).FormulaA1 = $"IF(K{row}=\"\",\"\",K{row}+L{row}-M{row}-N{row}-O{row})";
            }
        }
        else
        {
            sheet.Cell(1, 17).Value = ar ? "الحالة" : "Status"; sheet.Cell(1, 18).Value = ar ? "الفئة" : "Category";
            var page = await ListAsync(filter with { Page = 1, PageSize = 200 }, ct); Require(page.TotalCount <= 10000, "قلّل فترة التصدير", "Narrow the export period (maximum 10,000 records)");
            var records = page.Items.ToList(); for (var p = 2; records.Count < page.TotalCount; p++) records.AddRange((await ListAsync(filter with { Page = p, PageSize = 200 }, ct)).Items);
            var row = 2;
            foreach (var record in records)
            {
                var c = record.Calculation; var legacy = record.Source.StartsWith("LEGACY"); var first = true;
                foreach (var line in c.Lines)
                {
                    if (first) { sheet.Cell(row, 1).Value = c.Date.ToDateTime(TimeOnly.MinValue); sheet.Cell(row, 2).Value = c.EmployeeCode + " | " + c.EmployeeName; sheet.Cell(row, 3).Value = c.JobTitle; sheet.Cell(row, 4).Value = c.BankName; sheet.Cell(row, 5).Value = c.Month; }
                    if (!legacy) { sheet.Cell(row, 6).Value = line.Company / 100m; sheet.Cell(row, 7).Value = line.Bucket; if (line.FlatTarget.HasValue) sheet.Cell(row, 8).Value = line.FlatTarget.Value / 100m; sheet.Cell(row, 10).Value = line.Rate / 100m; }
                    sheet.Cell(row, 9).Value = line.CollectionAmount; sheet.Cell(row, 11).Value = line.Gross;
                    if (first) { sheet.Cell(row, 12).Value = c.Bonus; if (!legacy) { sheet.Cell(row, 13).Value = c.Advances; sheet.Cell(row, 15).Value = c.Tax; } sheet.Cell(row, 14).Value = c.Deduction; sheet.Cell(row, 16).Value = c.Net; }
                    sheet.Cell(row, 17).Value = record.Status; sheet.Cell(row, 18).Value = c.Category; first = false; row++;
                }
            }
            var totals = page.Totals; sheet.Cell(row, 2).Value = ar ? "الإجمالي" : "Total";
            var cols = new[] { 9, 11, 12, 13, 14, 15, 16 }; var values = new[] { totals.CollectionAmount, totals.Gross, totals.Bonus, totals.Advances, totals.Deduction, totals.Tax, totals.Net };
            for (var i = 0; i < cols.Length; i++) sheet.Cell(row, cols[i]).Value = values[i]; sheet.Row(row).Style.Font.Bold = true;
        }
        Style(sheet, kind == "template" ? 16 : 18, ar); return WorkbookBytes(workbook);
    }
}
