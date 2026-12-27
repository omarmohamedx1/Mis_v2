namespace MIS.Application.Scoring;

public sealed record CollectionFinancialTargetInput(
    string Segment,
    decimal? Arrears,
    decimal? Achieved,
    decimal? TargetPercent);

public sealed record CollectionFinancialTargetResult(
    string Segment,
    decimal? Arrears,
    decimal? TargetPercent,
    decimal? TargetAmount,
    decimal? Achieved,
    decimal? Remaining,
    decimal? AchievementPercent);

public static class CollectionFinancialTargetCalculator
{
    public static CollectionFinancialTargetResult Calculate(CollectionFinancialTargetInput input)
    {
        decimal? target = input.Arrears.HasValue && input.TargetPercent.HasValue
            ? input.Arrears.Value * input.TargetPercent.Value / 100m
            : null;
        decimal? remaining = target.HasValue && input.Achieved.HasValue
            ? Math.Max(0m, target.Value - input.Achieved.Value)
            : null;
        decimal? achievement = target is > 0 && input.Achieved.HasValue
            ? input.Achieved.Value / target.Value * 100m
            : null;
        return new(input.Segment, input.Arrears, input.TargetPercent, target, input.Achieved, remaining, achievement);
    }

    public static decimal? SumKnown(IEnumerable<decimal?> values)
    {
        var rows = values.ToArray();
        return rows.Length > 0 && rows.All(value => value.HasValue)
            ? rows.Sum(value => value!.Value)
            : null;
    }
}
