using MIS.Application.DTOs.Collections;
using MIS.Infrastructure.Services;
using Xunit;

namespace MIS.Domain.Tests;

public sealed class CollectionScoreCalculatorTests
{
    private static CollectionScoreCellDto Setting(string category, decimal? target, decimal? weight) =>
        new(category, 999, 999, target, 999, 999, 999, weight, 999, 999);

    private static CollectionScoreCalculator.CaseInput[] Cases(int bucket,
        params (string Movement, int Count, decimal Balance)[] rows) => rows.SelectMany(row =>
            Enumerable.Range(0, row.Count).Select(index => new CollectionScoreCalculator.CaseInput(
                bucket, index == 0 ? row.Balance : 0, row.Movement, 100, 0))).ToArray();

    [Fact]
    public void Bkt1_matches_reference_and_does_not_score_norm_or_stab()
    {
        var inputs = Cases(1, ("STAB", 52, 2132520), ("NORM", 21, 863317), ("FWD", 74, 3912994));
        var result = CollectionScoreCalculator.Calculate("BKT1", "v", [Setting("STAB", 99, 99), Setting("NORM", 10, 0), Setting("FWD", 45, 10)], inputs, true);
        Assert.Empty(result.Issues!);
        Assert.Equal(147, result.CaseCount);
        Assert.Equal(6908831m, result.ActualBalance);
        Assert.Equal(10m, result.Weight);
        Assert.Equal(7.95m, decimal.Round(result.Score!.Value, 2));
        var fwd = result.Categories.Single(item => item.Category == "FWD");
        Assert.Equal(74, fwd.CaseCount);
        Assert.Equal(-3912994m, fwd.ActualBalance);
        Assert.Equal(-3108973.95m, fwd.TargetBalance);
        Assert.Equal(-804020.05m, fwd.Missing);
        Assert.Equal(79.45m, decimal.Round(fwd.ActualVsTarget!.Value, 2));
        Assert.Equal(0m, result.Categories.Single(item => item.Category == "NORM").Score);
        Assert.Equal(0m, result.Categories.Single(item => item.Category == "NORM").Weight);
        Assert.Equal(45m, result.Categories.Single(item => item.Category == "STAB").TargetPercent);
    }

    [Theory]
    [InlineData(2, 57, 1061469, 48, 846147, 61, 413428, 177, 4241569, 20, 10, 40, 9, 4, 17, 18.84)]
    [InlineData(3, 42, 483721, 29, 213574, 23, 380048, 202, 3533089, 15, 10, 55, 9, 3, 16, 16.74)]
    [InlineData(4, 15, 184542, 40, 635893, 10, 71456, 306, 5217270, 10, 5, 80, 7, 3, 6, 13.61)]
    [InlineData(5, 3, 43181, 9, 127881, 18, 29961, 243, 2154490, 10, 5, 90, 7, 3, 6, 10.47)]
    public void Remaining_reference_buckets_match_counts_scores_and_signed_variances(int bucket,
        int stabCount, decimal stab, int bwdCount, decimal bwd, int normCount, decimal norm, int fwdCount, decimal fwd,
        decimal bwdTarget, decimal normTarget, decimal fwdTarget, decimal bwdWeight, decimal normWeight, decimal fwdWeight, decimal expected)
    {
        var result = CollectionScoreCalculator.Calculate($"BKT{bucket}", "v",
            [Setting("STAB", null, null), Setting("BWD", bwdTarget, bwdWeight), Setting("NORM", normTarget, normWeight), Setting("FWD", fwdTarget, fwdWeight)],
            Cases(bucket, ("STAB", stabCount, stab), ("BWD", bwdCount, bwd), ("NORM", normCount, norm), ("FWD", fwdCount, fwd)), true);
        Assert.Empty(result.Issues!);
        Assert.Equal(stabCount + bwdCount + normCount + fwdCount, result.CaseCount);
        Assert.Equal(expected, decimal.Round(result.Score!.Value, 2));
        var stable = result.Categories.Single(item => item.Category == "STAB");
        Assert.Equal(100 - bwdTarget - normTarget - fwdTarget, stable.TargetPercent);
        if (bucket == 5) { Assert.Equal(-5, stable.TargetPercent); Assert.True(stable.TargetBalance < 0); Assert.True(stable.Missing > 0); }
    }

    [Theory]
    [InlineData(1, 9, 2)] [InlineData(1, 10, 1)] [InlineData(1, 11, 0)]
    [InlineData(2, 9, 2)] [InlineData(2, 15, 1)] [InlineData(2, 16, 0)]
    [InlineData(3, 9, 3)] [InlineData(3, 10, 2)] [InlineData(3, 15, 1)]
    [InlineData(4, 19, 2)] [InlineData(5, 24, 2)]
    [InlineData(6, 9, 2)] [InlineData(6, 15, 1)] [InlineData(6, 16, 0)]
    public void Movement_thresholds_preserve_workbook_variants_and_equality(int bucket, decimal payment, int expected) =>
        Assert.Equal(expected, CollectionScoreCalculator.EndingBucket(bucket, payment, [1, 5, 5, 5, 5, 5]));

    [Fact]
    public void All_forward_bkt1_has_zero_score_and_missing_data_never_becomes_zero()
    {
        CollectionScoreCellDto[] settings = [Setting("STAB", null, null), Setting("NORM", 10, 0), Setting("FWD", 45, 10)];
        var forward = CollectionScoreCalculator.Calculate("BKT1", "v", settings, Cases(1, ("FWD", 3, 100)), true);
        Assert.Equal(0m, forward.Score);
        Assert.Equal(45m, forward.Categories.Single(item => item.Category == "FWD").ActualVsTarget);
        var detailed = CollectionScoreCalculator.AnalyzeWorkbook([forward], Cases(1, ("FWD", 3, 100)), true);
        Assert.Equal(4.5m, detailed.DetailedBuckets.Single().Score);
        var missing = CollectionScoreCalculator.Calculate("BKT1", "v", settings, [], false);
        Assert.Null(missing.CaseCount); Assert.Null(missing.Score);
        Assert.All(missing.Categories, item => { Assert.Null(item.ActualBalance); Assert.Null(item.CaseCount); Assert.Null(item.Score); });
        Assert.Contains("MISSING_PERIOD_SOURCE", missing.Issues!);
    }

    [Fact]
    public void More_uses_starting_dues_and_uncapped_payment_ratio()
    {
        var result = CollectionScoreCalculator.Calculate("BKT6", "v", [Setting("MORE", 4, null)],
            [new(6, 999, null, 7703950.2564m, 67257)], true);
        Assert.Equal(21.825491m, decimal.Round(result.Score!.Value, 6));
        var high = CollectionScoreCalculator.Calculate("BKT6", "v", [Setting("MORE", 4, null)], [new(6, 1000, null, 100, 50)], true);
        Assert.Equal(1250m, high.Score);
    }

    [Fact]
    public void Unknown_opening_bucket_does_not_produce_partial_totals()
    {
        var result = CollectionScoreCalculator.Calculate("BKT2", "v",
            [Setting("STAB", null, null), Setting("BWD", 20, 9), Setting("NORM", 10, 4), Setting("FWD", 40, 17)],
            [new(null, 100, null, 10, 0), new(2, 100, "STAB", 10, 10)], true);
        Assert.Null(result.CaseCount); Assert.Null(result.ActualBalance); Assert.Null(result.Score);
        Assert.Contains("MISSING_OPENING_BUCKET", result.Issues!);
    }

    [Fact]
    public void Ratios_are_capped_before_scoring_and_zero_denominators_are_explicit()
    {
        CollectionScoreCellDto[] settings = [Setting("STAB", null, null), Setting("BWD", 1, 9), Setting("NORM", 1, 4), Setting("FWD", 40, 17)];
        var high = CollectionScoreCalculator.Calculate("BKT2", "v", settings,
            Cases(2, ("BWD", 1, 50), ("NORM", 1, 49), ("FWD", 1, 1)), true);
        Assert.Equal(200m, high.Categories.Single(item => item.Category == "BWD").ActualVsTarget);
        Assert.Equal(18m, high.Categories.Single(item => item.Category == "BWD").Score);
        Assert.Equal(200m, high.Categories.Single(item => item.Category == "FWD").ActualVsTarget);
        Assert.Equal(34m, high.Categories.Single(item => item.Category == "FWD").Score);
        var zero = CollectionScoreCalculator.Calculate("BKT2", "v", settings, Cases(2, ("STAB", 1, 100)), true);
        Assert.Null(zero.Categories.Single(item => item.Category == "FWD").Score);
        Assert.Contains("ZERO_RATIO_BASE", zero.Issues!);
    }

    [Fact]
    public void Workbook_cached_source_aggregates_match_all_six_bucket_scores_and_final_score()
    {
        var cases = new[]
        {
            new CollectionScoreCalculator.CaseInput(1, 799430.88m, "STAB", 78401.252m, 78425.23m, 22),
            new CollectionScoreCalculator.CaseInput(1, 56912.21m, "NORM", 2045.0258m, 5223.3416m, 1),
            new CollectionScoreCalculator.CaseInput(1, 6052488.025m, "FWD", 644455.5193m, 9600m, 124),
            new CollectionScoreCalculator.CaseInput(2, 689667.69m, "STAB", 151212.1702m, 76870.95m, 29),
            new CollectionScoreCalculator.CaseInput(2, 481532.8586m, "BWD", 146527.2013m, 147019.15m, 36),
            new CollectionScoreCalculator.CaseInput(2, 25792.3m, "NORM", 7653.34m, 10726.54m, 5),
            new CollectionScoreCalculator.CaseInput(2, 5365620.7548m, "FWD", 1189299.3846m, 8072m, 273),
            new CollectionScoreCalculator.CaseInput(3, 145251.89m, "STAB", 61924.3296m, 18981m, 12),
            new CollectionScoreCalculator.CaseInput(3, 145319.25m, "BWD", 64303.01m, 60221m, 18),
            new CollectionScoreCalculator.CaseInput(3, 255613.6m, "NORM", 74140.58m, 84484.39m, 5),
            new CollectionScoreCalculator.CaseInput(3, 4064247.1647m, "FWD", 1325562.4859m, 1952m, 261),
            new CollectionScoreCalculator.CaseInput(4, 71484.1m, "STAB", 42324.38m, 8870m, 7),
            new CollectionScoreCalculator.CaseInput(4, 83285.44m, "BWD", 58335.99m, 54679.53m, 11),
            new CollectionScoreCalculator.CaseInput(4, 26055.07m, "NORM", 20043.37m, 20043.37m, 1),
            new CollectionScoreCalculator.CaseInput(4, 5928336.99m, "FWD", 2519659.4624m, 6470m, 352),
            new CollectionScoreCalculator.CaseInput(5, 40156.58m, "STAB", 20177.48m, 5500m, 2),
            new CollectionScoreCalculator.CaseInput(5, 0m, "BWD", 0m, 0m, 0),
            new CollectionScoreCalculator.CaseInput(5, 1060.37m, "NORM", 1060.38m, 1071.67m, 4),
            new CollectionScoreCalculator.CaseInput(5, 2314296.85m, "FWD", 1512816.6552m, 800m, 267),
            new CollectionScoreCalculator.CaseInput(6, 102029.82m, "BWD", 45845.24m, 9500m, 4),
            new CollectionScoreCalculator.CaseInput(6, 5424.09m, "NORM", 5198.52m, 5425m, 1),
            new CollectionScoreCalculator.CaseInput(6, 11634346.79m, "FWD", 7652906.4964m, 300m, 549),
        };
        CollectionScoreCellDto[] Settings(int bucket) => bucket switch
        {
            1 => [Setting("STAB", null, null), Setting("NORM", 10, 0), Setting("FWD", 45, 10)],
            2 => [Setting("STAB", null, null), Setting("BWD", 20, 9), Setting("NORM", 10, 4), Setting("FWD", 40, 17)],
            3 => [Setting("STAB", null, null), Setting("BWD", 15, 9), Setting("NORM", 10, 3), Setting("FWD", 55, 16)],
            4 => [Setting("STAB", null, null), Setting("BWD", 10, 7), Setting("NORM", 5, 3), Setting("FWD", 80, 6)],
            5 => [Setting("STAB", null, null), Setting("BWD", 10, 7), Setting("NORM", 5, 3), Setting("FWD", 90, 6)],
            _ => [Setting("MORE", 4, 10)],
        };
        var buckets = Enumerable.Range(1, 6).Select(bucket =>
            CollectionScoreCalculator.Calculate($"BKT{bucket}", "v", Settings(bucket), cases, true)).ToArray();
        var analysis = CollectionScoreCalculator.AnalyzeWorkbook(buckets, cases, true);
        void Near(decimal expected, decimal? actual) =>
            Assert.InRange(Math.Abs(expected - Assert.IsType<decimal>(actual)), 0m, 0.01m);

        var expectedScores = new[] { 5.1366875719675633m, 11.776072167128881m, 13.537064456260591m,
            6.1566047039198795m, 5.5231823238948268m, 4.9406471658328621m };
        for (var index = 0; index < buckets.Length; index++)
        {
            Assert.Equal(new[] { 147, 343, 296, 371, 273, 554 }[index], buckets[index].CaseCount);
            Near(expectedScores[index], buckets[index].Score);
        }
        Near(38288352.7231m, analysis.TotalOutstanding);
        Near(614235.1716m, analysis.TotalPaid);
        Near(7703950.2564m, analysis.Due.TotalDues);
        Assert.Equal(1430, analysis.Bkt1To5CaseCount);
        Assert.Equal(153, analysis.NonForwardCaseCount);
        Near(153m / 1430m, analysis.NonForwardShareWithinBkt1To5);
        Assert.Equal(1984, analysis.TotalCaseCount);
        Near(153m / 1984m, analysis.NonForwardShareOfTotalCases);
        Near(42.129611223171743m, analysis.BalanceScore);
        Near(38.410714817437857m, analysis.ScoreAll);
        Near(38.410714817437849m, analysis.DetailedFinalScore);
        Assert.Equal(-5m, buckets[4].Categories.Single(item => item.Category == "STAB").TargetPercent);
        Assert.Equal(10m, analysis.Due.Weight);
        Assert.Equal(0m, buckets[0].Categories.Single(item => item.Category == "NORM").Weight);
    }

    [Fact]
    public void Direct_workbook_follow_rate_labels_are_parsed_without_rederiving_movements()
    {
        Assert.Equal("STAB", CollectionScoreCalculator.ParseMovement("Bkt 1-Stab"));
        Assert.Equal("NORM", CollectionScoreCalculator.ParseMovement("Bkt 1-Norm"));
        Assert.Equal("FWD", CollectionScoreCalculator.ParseMovement("Bkt 1-Fwd"));
        Assert.Equal("BWD", CollectionScoreCalculator.ParseMovement("Bkt 2-BWD"));
        Assert.Null(CollectionScoreCalculator.ParseMovement("unapproved label"));
    }
}
