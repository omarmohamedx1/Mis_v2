using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using MIS.Application.Common;

namespace MIS.Infrastructure.Services;

internal sealed record ParsedCollectionRow(
    int RowNumber,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyDictionary<string, string> OriginalValues);

internal static class CollectionImportParser
{
    public const int MaximumRows = 20_000;
    public const int MaximumColumns = 100;
    private static readonly HashSet<string> IdentifierHeaders = CollectionFileRowMapper.Columns.Account
        .Concat(CollectionFileRowMapper.Columns.Card)
        .Concat(CollectionFileRowMapper.Columns.CustomerCode)
        .Concat(CollectionFileRowMapper.Columns.National)
        .Concat(CollectionFileRowMapper.Columns.Mobile1)
        .Concat(CollectionFileRowMapper.Columns.Mobile2)
        .Concat(CollectionFileRowMapper.Columns.Mobile3)
        .Concat(CollectionFileRowMapper.Columns.Contract)
        .Select(NormalizeHeader).ToHashSet(StringComparer.OrdinalIgnoreCase);

    static CollectionImportParser() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static async Task<IReadOnlyCollection<ParsedCollectionRow>> ParseAsync(Stream stream, string extension, CancellationToken token,
        IReadOnlyCollection<string>? sheetNames = null, bool collectionLayout = false)
    {
        if (!stream.CanSeek) throw new HrValidationException("The stored import file must be seekable.");
        stream.Position = 0;
        try
        {
            return extension switch
            {
                ".csv" => await ParseCsvAsync(stream, token, collectionLayout),
                ".xlsx" => ParseWorkbook(stream, false, token, sheetNames, collectionLayout),
                ".xls" => ParseWorkbook(stream, true, token, sheetNames, collectionLayout),
                _ => throw new HrValidationException("Only CSV, XLSX, and XLS collection imports are supported.")
            };
        }
        catch (Exception error) when (error is ExcelReaderException or InvalidDataException or DecoderFallbackException or CsvHelperException)
        {
            throw new HrValidationException(ApiTextLocalizer.IsArabic
                ? "تعذر قراءة الملف. تأكد من سلامته وأنه محفوظ بصيغة إكسيل أو CSV مدعومة."
                : "The file could not be read. Check that it is a valid Excel or CSV file.");
        }
    }

    internal static bool IsInstructionSheet(string? name) =>
        !string.IsNullOrWhiteSpace(name) && System.Text.RegularExpressions.Regex.IsMatch(name, "instruction|تعليمات|reference data|مرجع", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    internal static bool IsCollectionReferenceSheet(string? name) =>
        IsInstructionSheet(name) || string.Equals(name?.Trim(), "Drop", StringComparison.OrdinalIgnoreCase);

    private static async Task<IReadOnlyCollection<ParsedCollectionRow>> ParseCsvAsync(Stream stream, CancellationToken token, bool collectionLayout)
    {
        var prefix = new byte[Math.Min(4096, (int)stream.Length)]; _ = await stream.ReadAsync(prefix, token); if (prefix.Any(x => x == 0)) throw new HrValidationException("The CSV file contains binary data."); stream.Position = 0;
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), true, leaveOpen: true);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            BadDataFound = _ => throw new HrValidationException("The CSV file contains malformed data."),
            MissingFieldFound = null,
            DetectDelimiter = collectionLayout,
            TrimOptions = TrimOptions.Trim
        });
        if (!await csv.ReadAsync() || !csv.ReadHeader()) throw new HrValidationException("The CSV file does not contain a header row.");
        var rawHeaders = (csv.HeaderRecord ?? []).Select(Limit).ToArray();
        if (!collectionLayout) ValidateHeaders(rawHeaders);
        else ValidateCollectionHeaders(rawHeaders, null);
        var rows = new List<ParsedCollectionRow>();
        while (await csv.ReadAsync())
        {
            token.ThrowIfCancellationRequested();
            var cells = (csv.Parser.Record ?? []).Select(Limit).ToArray();
            AddRow(rows, csv.Parser.Row, rawHeaders, cells, null, collectionLayout);
        }
        if (rows.Count == 0) throw new HrValidationException("The import file does not contain data rows."); return rows;
    }

    private static IReadOnlyCollection<ParsedCollectionRow> ParseWorkbook(Stream stream, bool legacy, CancellationToken token,
        IReadOnlyCollection<string>? sheetNames, bool collectionLayout)
    {
        var signature = new byte[8]; _ = stream.Read(signature);
        var valid = legacy
            ? signature.SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 })
            : signature[0] == 0x50 && signature[1] == 0x4B;
        if (!valid) throw new HrValidationException(legacy ? "The XLS file signature is invalid." : "The XLSX file signature is invalid.");
        stream.Position = 0;
        using var reader = legacy
            ? ExcelReaderFactory.CreateBinaryReader(stream, new ExcelReaderConfiguration { LeaveOpen = true })
            : ExcelReaderFactory.CreateOpenXmlReader(stream, new ExcelReaderConfiguration { LeaveOpen = true });
        var wanted = sheetNames?.Where(name => !string.IsNullOrWhiteSpace(name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = new List<ParsedCollectionRow>();
        var anySheet = false;
        do
        {
            token.ThrowIfCancellationRequested();
            var sheetName = reader.Name ?? string.Empty;
            var selected = wanted is { Count: > 0 }
                ? wanted.Contains(sheetName)
                : !(collectionLayout ? IsCollectionReferenceSheet(sheetName) : IsInstructionSheet(sheetName));
            if (!selected) continue;
            anySheet = true;
            string[] rawHeaders = [];
            var missing = Array.Empty<string>();
            var inspected = 0;
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                var candidate = Enumerable.Range(0, reader.FieldCount)
                    .Select(i => Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture)?.Trim() ?? "").ToArray();
                var last = Array.FindLastIndex(candidate, header => header.Length > 0);
                if (last < 0) continue;
                rawHeaders = candidate[..(last + 1)];
                if (!collectionLayout) break;
                missing = CollectionFileRowMapper.MissingRequiredImportColumns(rawHeaders).ToArray();
                if (missing.Length == 0 || ++inspected >= 25) break;
            }
            if (rawHeaders.Length == 0) continue;
            if (missing.Length > 0)
                ValidateCollectionHeaders(rawHeaders, sheetName);
            rawHeaders = rawHeaders.Select(Limit).ToArray();
            if (!collectionLayout) ValidateHeaders(rawHeaders);
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                var last = reader.FieldCount - 1;
                while (last >= rawHeaders.Length && reader.GetValue(last) is null) last--;
                var cells = Enumerable.Range(0, last + 1)
                    .Select(index => FormatCellValue(reader.GetValue(index), index < rawHeaders.Length ? rawHeaders[index] : null,
                        reader.GetNumberFormatString(index))).ToArray();
                AddRow(rows, rows.Count + 1, rawHeaders, cells, sheetName, collectionLayout);
            }
        } while (reader.NextResult());
        if (!anySheet) throw new HrValidationException("The selected worksheet was not found.");
        if (rows.Count == 0) throw new HrValidationException("The workbook does not contain data rows.");
        return rows;
    }

    private static void ValidateCollectionHeaders(string[] headers, string? sheetName)
    {
        var missing = CollectionFileRowMapper.MissingRequiredImportColumns(headers);
        if (missing.Count == 0) return;
        var source = sheetName is null ? "The CSV file" : $"Worksheet '{sheetName}'";
        throw new HrValidationException($"{source} is missing required collection columns: {string.Join(", ", missing)}.");
    }

    private static void AddRow(List<ParsedCollectionRow> rows, int rowNumber, string[] rawHeaders, string[] cells,
        string? sheetName, bool collectionLayout)
    {
        var lastValue = Array.FindLastIndex(cells, value => !string.IsNullOrWhiteSpace(value));
        if (lastValue < 0) return;
        if (rows.Count >= MaximumRows) throw new HrValidationException($"Collection imports cannot exceed {MaximumRows:N0} rows.");
        if (!collectionLayout && lastValue >= rawHeaders.Length)
            throw new HrValidationException("Every import column containing data must have a header.");

        var width = Math.Max(rawHeaders.Length, lastValue + 1);
        if (width > (collectionLayout ? BankPortfolioFileInspector.MaximumColumns : MaximumColumns))
            throw new HrValidationException("The import header count is invalid.");
        var labels = collectionLayout
            ? AttendanceImportParser.BuildHeaders(rawHeaders, width, NormalizeHeader)
            : rawHeaders;
        var headers = collectionLayout ? labels.Select(NormalizeHeader).ToArray() : ValidateHeaders(labels);
        var originalValues = new Dictionary<string, string>(width, StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, string>(width + 1, StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < width; index++)
        {
            var value = index < cells.Length ? cells[index] : string.Empty;
            originalValues.Add(labels[index], value);
            values.Add(headers[index], value);
        }
        if (!string.IsNullOrWhiteSpace(sheetName)) values["_sheet"] = sheetName;
        rows.Add(new ParsedCollectionRow(rowNumber, values, originalValues));
    }

    private static string[] ValidateHeaders(string[] headers)
    {
        if (headers.Length == 0 || headers.Length > MaximumColumns) throw new HrValidationException("The import header count is invalid.");
        if (headers.Any(string.IsNullOrWhiteSpace)) throw new HrValidationException("Every import column must have a header.");
        var normalized = headers.Select((header, index) =>
        {
            var key = NormalizeHeader(header);
            return key.Length == 0 ? $"column{index + 1}" : key;
        }).ToArray();
        if (normalized.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Length) throw new HrValidationException("Import column headers must be unique.");
        return normalized;
    }

    internal static string NormalizeHeader(string? value) =>
        new((value ?? string.Empty).Normalize(NormalizationForm.FormKC).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    internal static string FormatCellValue(object? value, string? header, string? numberFormat)
    {
        if (value is null) return string.Empty;
        if (value is DateTime dateTime) return Limit(dateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (value is double number)
        {
            var normalizedHeader = NormalizeHeader(header);
            if (normalizedHeader is "تاريخالمحضر" or "تاريخالحكم")
            {
                try { return Limit(DateTime.FromOADate(number).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); }
                catch (ArgumentException) { }
            }

            if (numberFormat is { Length: > 0 and <= 64 } format && format.All(character => character == '0')
                && number >= 0 && number == Math.Truncate(number))
                return Limit(number.ToString(format, CultureInfo.InvariantCulture));

            if (IdentifierHeaders.Contains(normalizedHeader)
                || normalizedHeader is "installmentuniqueid" or "serial" or "رقمالمحضر")
                return Limit(number.ToString("0", CultureInfo.InvariantCulture));
        }

        return Limit(Convert.ToString(value, CultureInfo.InvariantCulture));
    }

    private static string Limit(string? value) { var result = value?.Trim() ?? string.Empty; if (result.Length > 4000) throw new HrValidationException("An import cell exceeds 4,000 characters."); return result; }
}
