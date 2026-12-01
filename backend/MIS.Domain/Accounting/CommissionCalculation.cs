namespace MIS.Domain.Accounting;

/// <summary>Percentages are percentage points (2 means 2%), supplied by the applicable rule snapshot.</summary>
public sealed record CommissionCalculationLine(decimal CollectionAmount, decimal Rate);
public sealed record CalculatedCommissionLine(decimal CollectionAmount, decimal Rate, decimal Gross);
public sealed record CommissionCalculationResult(
    IReadOnlyList<CalculatedCommissionLine> Lines,
    decimal Gross, decimal Bonus, decimal Advances, decimal Deduction,
    decimal TaxRate, decimal Tax, decimal Net);

/// <summary>
/// Side-effect-free arithmetic for the workbook workflow. Does not select rules,
/// classify or settle advances, approve records, or post financial transactions.
/// Existing historical commissions continue to use their stored calculations.
/// </summary>
public static class CommissionCalculation
{
    public static CommissionCalculationResult Preview(
        IEnumerable<CommissionCalculationLine> lines,
        decimal taxRate, decimal bonus = 0, decimal advances = 0, decimal deduction = 0)
    {
        ArgumentNullException.ThrowIfNull(lines);
        Percentage(taxRate);
        Currency(bonus); Currency(advances); Currency(deduction);
        var calculated = lines.Select(line =>
        {
            ArgumentNullException.ThrowIfNull(line);
            if (line.CollectionAmount is < 0 or > 9999999999999.99m || decimal.Round(line.CollectionAmount, 6) != line.CollectionAmount)
                throw new ArgumentOutOfRangeException(nameof(lines), "Collection amounts support up to six decimal places.");
            Percentage(line.Rate);
            return new CalculatedCommissionLine(line.CollectionAmount, line.Rate,
                Money(line.CollectionAmount * line.Rate / 100m));
        }).ToArray();
        if (calculated.Length == 0) throw new ArgumentException("At least one commission line is required.", nameof(lines));

        // Match the existing commission rounding convention. Adjustments belong to
        // the employee's combined record, never to each individual BKT line.
        var gross = calculated.Sum(line => line.Gross);
        Currency(gross);
        var tax = Money(gross * taxRate / 100m);
        var net = gross + bonus - advances - deduction - tax;
        // Preserve a negative preview for explicit workflow validation; never
        // silently clamp deductions to zero or invent a carry-forward settlement.
        return new(Array.AsReadOnly(calculated), gross, bonus, advances, deduction, taxRate, tax, net);
    }

    private static decimal Money(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    private static void Percentage(decimal value)
    {
        if (value is < 0 or > 100 || decimal.Round(value, 5) != value)
            throw new ArgumentOutOfRangeException(nameof(value), "A percentage must be between 0 and 100 with at most five decimal places.");
    }

    private static void Currency(decimal value)
    {
        if (value is < 0 or > 9999999999999.99m || decimal.Round(value, 2) != value)
            throw new ArgumentOutOfRangeException(nameof(value), "A non-negative monetary amount with at most two decimal places is required.");
    }
}
