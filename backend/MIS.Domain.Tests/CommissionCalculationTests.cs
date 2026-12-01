using MIS.Domain.Accounting;
using Xunit;

namespace MIS.Domain.Tests;

public sealed class CommissionCalculationTests
{
    [Fact]
    public void Approved_four_category_example_uses_gross_tax_and_net_without_circular_reference()
    {
        decimal[] rates = [2m, 1m, .5m, .25m];
        decimal[] expectedGross = [2000m, 1000m, 500m, 250m];
        decimal[] expectedNet = [1960m, 980m, 490m, 245m];
        var results = rates.Select(rate => CommissionCalculation.Preview([new(100000m, rate)], 2m)).ToArray();
        Assert.Equal(expectedGross, results.Select(x => x.Gross));
        Assert.Equal(expectedNet, results.Select(x => x.Net));
        Assert.Equal(3675m, results.Sum(x => x.Net));
    }

    [Fact]
    public void Multiple_buckets_apply_bonus_advances_and_deduction_once_to_the_combined_record()
    {
        var result = CommissionCalculation.Preview([new(50000m, 2m), new(50000m, 3m)], 2m, 100m, 200m, 50m);
        Assert.Equal(2500m, result.Gross);
        Assert.Equal(50m, result.Tax);
        Assert.Equal(2300m, result.Net);
        Assert.Equal(new[] { 1000m, 1500m }, result.Lines.Select(x => x.Gross));
    }

    [Fact]
    public void Five_decimal_percentages_remain_decimal_and_money_uses_existing_away_from_zero_rounding()
    {
        var result = CommissionCalculation.Preview([new(100000m, .03125m)], 2m);
        Assert.Equal(31.25m, result.Gross);
        Assert.Equal(.63m, result.Tax);
        Assert.Equal(30.62m, result.Net);
        Assert.Equal(.03125m, result.Lines[0].Rate);
    }

    [Fact]
    public void Rate_changes_do_not_mutate_an_existing_calculation_result()
    {
        var source = new[] { new CommissionCalculationLine(100000m, 2m) };
        var historical = CommissionCalculation.Preview(source, 2m);
        source[0] = source[0] with { Rate = 3m };
        var recalculated = CommissionCalculation.Preview(source, 2m);
        Assert.Equal(1960m, historical.Net);
        Assert.Equal(2m, historical.Lines[0].Rate);
        Assert.Equal(2940m, recalculated.Net);
    }

    [Fact]
    public void Tax_is_explicit_and_editable_not_assumed_or_taken_from_bonus()
    {
        Assert.Equal(2000m, CommissionCalculation.Preview([new(100000m, 2m)], 0m).Net);
        var result = CommissionCalculation.Preview([new(100000m, 2m)], 3m, bonus: 100m);
        Assert.Equal(60m, result.Tax);
        Assert.Equal(2040m, result.Net);
    }

    [Fact]
    public void Invalid_amounts_rates_and_empty_lines_are_rejected_without_implicit_defaults()
    {
        Assert.Throws<ArgumentException>(() => CommissionCalculation.Preview([], 2m));
        foreach (var value in new[] { -1m, 100.00001m, .000001m })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CommissionCalculation.Preview([new(100m, value)], 2m));
            Assert.Throws<ArgumentOutOfRangeException>(() => CommissionCalculation.Preview([new(100m, 2m)], value));
        }
        foreach (var value in new[] { -1m, .001m, 10000000000000m })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CommissionCalculation.Preview([new(value == .001m ? .0000001m : value, 2m)], 2m));
            Assert.Throws<ArgumentOutOfRangeException>(() => CommissionCalculation.Preview([new(100m, 2m)], 2m, bonus: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => CommissionCalculation.Preview([new(100m, 2m)], 2m, advances: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => CommissionCalculation.Preview([new(100m, 2m)], 2m, deduction: value));
        }
    }

    [Fact]
    public void Negative_preview_is_not_silently_clamped_or_converted_to_a_settlement()
    {
        Assert.Equal(-2m, CommissionCalculation.Preview([new(100m, 2m)], 0m, advances: 4m).Net);
    }
}
