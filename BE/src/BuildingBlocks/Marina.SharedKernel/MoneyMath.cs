namespace Marina.SharedKernel;

/// <summary>
/// The single rounding policy for monetary amounts (plan section 9).
/// VAT must be calculated per invoice line and then summed.
/// </summary>
public static class MoneyMath
{
    public const int Scale = 2;

    public static decimal Round(decimal value) => Math.Round(value, Scale, MidpointRounding.AwayFromZero);

    public static decimal Vat(decimal netAmount, decimal vatPercent) =>
        Round(netAmount * vatPercent / 100m);
}
