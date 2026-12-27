using System.Globalization;
using MIS.Application.DTOs.Collections;

namespace MIS.Infrastructure.Services;

/// <summary>Calculates the upper BKT scorecard using period-bound opening balances.</summary>
public static class CollectionScoreCalculator
{
    public const string FormulaVersion = "EXCEL_SCORE_V1";

    public sealed record CaseInput(int? Bucket, decimal? Balance, string? Movement, decimal? Dues, decimal? Paid, int Count = 1);

    public static int EndingBucket(int opening, decimal payment, IReadOnlyList<decimal> dues)
    {
        if (opening is < 1 or > 6 || payment < 0 || dues.Count != 6 || dues.Any(value => value < 0))
            throw new ArgumentException("Invalid opening BKT, payment, or dues bands.");
        if (payment < dues[1]) return opening + 1;
        var sum = dues[1];
        if (opening == 1)
        {
            sum += dues[2];
            if (payment < sum) return 2;
        }
        else if (opening is 2 or 6)
        {
            sum += dues[2] + dues[3];
            if (payment < sum) return 2;
        }
        else
        {
            for (var band = 2; band <= Math.Max(2, opening); band++)
            {
                sum += dues[band];
                if (payment < sum) return opening - band + 2;
            }
        }
        return payment < sum + dues[0] ? 1 : 0;
    }

    public static string Movement(int opening, int ending) =>
        ending == 0 ? "NORM" : ending == opening ? "STAB" : ending < opening ? "BWD" : "FWD";

    public static CollectionScoreBucketDto Calculate(string code, string version,
        IReadOnlyCollection<CollectionScoreCellDto> settings, IReadOnlyCollection<CaseInput> cases,
        bool sourceAvailable)
    {
        var bucket = int.Parse(code[3..], CultureInfo.InvariantCulture);
        var cohort = cases.Where(item => item.Bucket == bucket).ToArray();
        var issues = new HashSet<string>(StringComparer.Ordinal);
        if (!sourceAvailable) issues.Add("MISSING_PERIOD_SOURCE");
        if (cases.Any(item => item.Bucket is null)) issues.Add("MISSING_OPENING_BUCKET");
        var bucketsComplete = cases.All(item => item.Bucket.HasValue);
        var balancesComplete = sourceAvailable && bucketsComplete && cohort.All(item => item.Balance.HasValue);
        var movementsComplete = sourceAvailable && bucketsComplete && cohort.All(item => item.Movement is not null &&
            !(bucket == 1 && item.Movement == "BWD"));
        if (!balancesComplete && sourceAvailable) issues.Add("MISSING_OPENING_BALANCE");
        if (!movementsComplete && sourceAvailable && bucket != 6) issues.Add("MISSING_MOVEMENT");
        decimal? balance = balancesComplete ? cohort.Sum(item => item.Balance!.Value) : null;
        if (bucket == 6)
        {
            var config = settings.Single(item => item.Category == "MORE");
            decimal? dues = sourceAvailable && bucketsComplete && cohort.All(item => item.Dues.HasValue) ? cohort.Sum(item => item.Dues!.Value) : null;
            decimal? paid = sourceAvailable && bucketsComplete && cohort.All(item => item.Paid.HasValue) ? cohort.Sum(item => item.Paid!.Value) : null;
            if (dues is null) issues.Add("MISSING_STARTING_DUES");
            if (paid is null) issues.Add("MISSING_PERIOD_PAYMENTS");
            if (config.TargetPercent is null or <= 0) issues.Add("MISSING_TARGETS");
            decimal? percent = dues > 0 ? paid / dues * 100 : null;
            decimal? ratio = config.TargetPercent > 0 ? percent / config.TargetPercent * 100 : null;
            var targetBalance = dues * config.TargetPercent / 100;
            var cell = config with { CaseCount = sourceAvailable && bucketsComplete ? cohort.Sum(item => item.Count) : null, ActualBalance = paid,
                TargetBalance = targetBalance, Missing = paid - targetBalance,
                Percent = percent, ActualVsTarget = ratio, Score = ratio };
            if (dues == 0) issues.Add("ZERO_BALANCE");
            return new(code, version, [cell], cell.CaseCount, balance, cell.TargetBalance, config.Weight, cell.Score, issues.ToArray(),
                TotalPaid: paid);
        }
        var targetsComplete = settings.Where(item => item.Category != "STAB").All(item => item.TargetPercent.HasValue);
        if (!targetsComplete) issues.Add("MISSING_TARGETS");
        bool IsScored(string category) => category != "STAB";
        var weightsComplete = settings.Where(item => IsScored(item.Category)).All(item => item.Weight.HasValue);
        if (!weightsComplete) issues.Add("MISSING_WEIGHTS");
        if (balance == 0) issues.Add("ZERO_BALANCE");
        decimal? totalPaid = sourceAvailable && bucketsComplete && cohort.All(item => item.Paid.HasValue)
            ? cohort.Sum(item => item.Paid!.Value) : null;
        if (totalPaid is null) issues.Add("MISSING_PERIOD_PAYMENTS");
        var rows = settings.Select(config =>
        {
            var category = config.Category;
            var matching = cohort.Where(item => item.Movement == category).ToArray();
            var sign = category == "FWD" ? -1m : 1m;
            decimal? actual = balancesComplete && movementsComplete ? sign * matching.Sum(item => item.Balance!.Value) : null;
            decimal? target = category == "STAB"
                ? targetsComplete ? 100 - settings.Where(item => item.Category != "STAB").Sum(item => item.TargetPercent!.Value) : null
                : config.TargetPercent;
            var targetBalance = balance * target / 100 * sign;
            decimal? percent = balance > 0 ? Math.Abs(actual ?? 0) / balance * 100 : null;
            if (actual is null) percent = null;
            decimal? ratio = category == "STAB" ? null : category == "FWD"
                ? percent > 0 ? Math.Min(target.GetValueOrDefault() / percent.Value, 2) : null
                : target > 0 ? Math.Min(percent.GetValueOrDefault() / target.Value, 2) : null;
            if (percent is null || target is null) ratio = null;
            if (IsScored(category) && percent.HasValue && target.HasValue && ratio is null && balance > 0) issues.Add("ZERO_RATIO_BASE");
            decimal? score = IsScored(category) ? ratio * config.Weight : null;
            // Workbook J5 changes the score, while the displayed achievement ratio keeps its normal formula.
            if (bucket == 1 && category == "FWD" && cohort.Length > 0 && matching.Length == cohort.Length && score.HasValue) score = 0;
            return config with { CaseCount = movementsComplete ? matching.Sum(item => item.Count) : null, ActualBalance = actual,
                TargetPercent = target, TargetBalance = targetBalance, Missing = actual - targetBalance,
                Percent = percent, Weight = IsScored(category) ? config.Weight : null,
                ActualVsTarget = ratio * 100, Score = score };
        }).ToArray();
        var scoringRows = rows.Where(item => IsScored(item.Category)).ToArray();
        decimal? totalScore = scoringRows.All(item => item.Score.HasValue) ? scoringRows.Sum(item => item.Score!.Value) : null;
        return new(code, version, rows, sourceAvailable && bucketsComplete ? cohort.Sum(item => item.Count) : null, balance,
            targetsComplete && balance.HasValue ? rows.Where(item => item.Category != "FWD").Sum(item => item.TargetBalance) : null,
            weightsComplete ? scoringRows.Sum(item => item.Weight) : null, totalScore, issues.ToArray(), TotalPaid: totalPaid);
    }

    public static CollectionScoreWorkbookAnalysisDto AnalyzeWorkbook(
        IReadOnlyCollection<CollectionScoreBucketDto> buckets,
        IReadOnlyCollection<CaseInput> cases,
        bool sourceAvailable)
    {
        var mainBuckets = Enumerable.Range(1, 6)
            .Select(number => buckets.SingleOrDefault(item => item.Code == $"BKT{number}"))
            .ToArray();
        var scoredCases = cases.Where(item => item.Bucket is >= 1 and <= 6).ToArray();
        int? bkt1To5CaseCount = mainBuckets.Take(5).All(item => item?.CaseCount.HasValue == true)
            ? mainBuckets.Take(5).Sum(item => item!.CaseCount!.Value)
            : null;
        int? totalCaseCount = mainBuckets.All(item => item?.CaseCount.HasValue == true)
            ? mainBuckets.Sum(item => item!.CaseCount!.Value)
            : null;
        var nonForwardCategories = new[] { new[] { "STAB", "NORM" }, new[] { "STAB", "BWD", "NORM" },
            new[] { "STAB", "BWD", "NORM" }, new[] { "STAB", "BWD", "NORM" }, new[] { "STAB", "BWD", "NORM" } };
        var nonForwardCaseCounts = GetNonForwardCaseCounts(mainBuckets, nonForwardCategories);
        int? nonForwardCaseCount = nonForwardCaseCounts is null ? null : nonForwardCaseCounts.Sum();
        decimal? nonForwardShareWithinBkt1To5 = nonForwardCaseCount.HasValue && bkt1To5CaseCount > 0
            ? (decimal)nonForwardCaseCount.Value / bkt1To5CaseCount.Value
            : null;
        decimal? nonForwardShareOfTotalCases = nonForwardCaseCount.HasValue && totalCaseCount > 0
            ? (decimal)nonForwardCaseCount.Value / totalCaseCount.Value
            : null;
        decimal? totalOutstanding = sourceAvailable && scoredCases.All(item => item.Balance.HasValue)
            ? mainBuckets.All(item => item?.ActualBalance.HasValue == true)
                ? mainBuckets.Sum(item => item!.ActualBalance!.Value) : null
            : null;
        decimal? totalPaid = sourceAvailable && scoredCases.All(item => item.Paid.HasValue)
            ? mainBuckets.All(item => item?.TotalPaid.HasValue == true)
                ? mainBuckets.Sum(item => item!.TotalPaid!.Value) : null
            : null;
        decimal? totalDues = sourceAvailable && scoredCases.Where(item => item.Bucket == 6).All(item => item.Dues.HasValue)
            ? scoredCases.Where(item => item.Bucket == 6).Sum(item => item.Dues!.Value)
            : null;
        var balanceBuckets = mainBuckets.Take(5).ToArray();
        decimal? balanceScore = balanceBuckets.All(item => item?.Score.HasValue == true)
            ? balanceBuckets.Sum(item => item!.Score!.Value) : null;
        var dueBucket = mainBuckets[5];
        var dueCell = dueBucket?.Categories.SingleOrDefault(item => item.Category == "MORE");
        var dueScore = dueBucket?.Score;
        var dueWeight = dueCell?.Weight;
        decimal? balanceWeight = dueWeight.HasValue ? 100m - dueWeight.Value : null;
        decimal? scoreAll = balanceScore.HasValue && dueScore.HasValue && dueWeight.HasValue
            ? balanceScore.Value * (100m - dueWeight.Value) / 100m + dueScore.Value * dueWeight.Value / 100m
            : null;

        decimal? balanceTotal = balanceBuckets.All(item => item?.ActualBalance.HasValue == true)
            ? balanceBuckets.Sum(item => item!.ActualBalance!.Value) : null;
        var detailBuckets = balanceBuckets.Select(bucket =>
        {
            if (bucket is null) return null;
            var detailCells = bucket.Categories.Where(cell => cell.Category != "STAB")
                .OrderBy(cell => cell.Category switch { "FWD" => 0, "BWD" => 1, "NORM" => 2, _ => 3 })
                .Select(cell =>
            {
                decimal? ratio = cell.Category == "FWD"
                    ? cell.Percent > 0 ? Math.Min(cell.TargetPercent.GetValueOrDefault() / cell.Percent.Value, 2m) : null
                    : cell.TargetPercent > 0 ? cell.Percent / cell.TargetPercent.Value : null;
                decimal? score = !ratio.HasValue || !cell.Weight.HasValue
                    ? null : ratio.Value * cell.Weight.Value;
                return new CollectionScoreDetailCellDto(cell.Category, cell.Percent, cell.TargetPercent, ratio,
                    cell.Weight, score);
            }).ToArray();
            decimal? score = detailCells.Where(item => item.Category != "STAB").All(item => item.Score.HasValue)
                ? detailCells.Where(item => item.Category != "STAB").Sum(item => item.Score!.Value) : null;
            decimal? share = balanceTotal > 0 && bucket.ActualBalance.HasValue
                ? bucket.ActualBalance.Value / balanceTotal.Value : null;
            return new CollectionScoreDetailBucketDto(bucket.Code, bucket.ActualBalance, share, score, null, null, detailCells);
        }).ToArray();
        decimal? detailedScore = detailBuckets.All(item => item?.Score.HasValue == true)
            ? detailBuckets.Sum(item => item!.Score!.Value) : null;
        decimal? balanceContribution = detailedScore.HasValue && balanceWeight.HasValue
            ? detailedScore.Value * balanceWeight.Value / 100m : null;
        decimal? dueContribution = dueScore.HasValue && dueWeight.HasValue
            ? dueScore.Value * dueWeight.Value / 100m : null;
        decimal? detailedFinal = balanceContribution.HasValue && dueContribution.HasValue
            ? balanceContribution.Value + dueContribution.Value : null;
        var due = new CollectionScoreDueAnalysisDto(totalDues, dueBucket?.CaseCount, dueCell?.TargetPercent,
            dueCell?.TargetBalance, dueBucket?.TotalPaid, dueCell?.Percent,
            dueCell?.ActualVsTarget / 100m,
            dueScore, dueWeight);
        return new CollectionScoreWorkbookAnalysisDto(totalOutstanding, totalPaid, bkt1To5CaseCount, nonForwardCaseCount,
            nonForwardShareWithinBkt1To5, totalCaseCount, nonForwardShareOfTotalCases, balanceScore, dueScore, scoreAll,
            detailedScore, balanceWeight, balanceContribution, dueWeight, dueContribution, detailedFinal,
            null, null, detailBuckets.Where(item => item is not null).Select(item => item!).ToArray(), due);
    }

    private static int[]? GetNonForwardCaseCounts(
        IReadOnlyList<CollectionScoreBucketDto?> buckets,
        IReadOnlyList<string[]> requiredCategories)
    {
        var counts = new List<int>();
        for (var index = 0; index < requiredCategories.Count; index++)
        {
            var bucket = buckets[index];
            if (bucket is null) return null;
            foreach (var category in requiredCategories[index])
            {
                var cell = bucket.Categories.SingleOrDefault(item => item.Category == category);
                if (cell?.CaseCount is null) return null;
                counts.Add(cell.CaseCount.Value);
            }
        }
        return counts.ToArray();
    }

    public static string? ParseMovement(string? value)
    {
        var text = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(text)) return null;
        var separator = text.LastIndexOf('-');
        if (separator >= 0) text = text[(separator + 1)..].Trim();
        return text switch
        {
            "STAB" => "STAB",
            "NORM" => "NORM",
            "FWD" => "FWD",
            "BWD" => "BWD",
            _ => null,
        };
    }

    public static int? ParseBucket(string? value)
    {
        var text = value?.Trim().Replace(" ", "").ToUpperInvariant();
        if (text is "MORE" or "BKTMORE" or "BKT6+") return 6;
        if (text?.StartsWith("BKT", StringComparison.Ordinal) == true) text = text[3..];
        return int.TryParse(text, out var bucket) && bucket is >= 0 and <= 6 ? bucket : null;
    }
}
