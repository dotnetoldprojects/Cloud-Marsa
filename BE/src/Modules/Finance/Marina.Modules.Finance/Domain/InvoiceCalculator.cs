using Marina.SharedKernel;

namespace Marina.Modules.Finance.Domain;

internal sealed record LineCalculation(
    decimal GrossAmount,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal VatAmount,
    decimal LineTotal);

internal static class InvoiceCalculator
{
    public static LineCalculation CalculateLine(
        decimal quantity,
        decimal unitPrice,
        decimal discountAmount,
        decimal vatPercent,
        bool pricesIncludeTax)
    {
        var gross = MoneyMath.Round(quantity * unitPrice);
        var discount = Math.Min(gross, Math.Max(0m, MoneyMath.Round(discountAmount)));
        var afterDiscount = MoneyMath.Round(gross - discount);

        if (vatPercent <= 0m)
        {
            return new LineCalculation(gross, discount, afterDiscount, 0m, afterDiscount);
        }

        if (pricesIncludeTax)
        {
            var net = MoneyMath.Round(afterDiscount / (1m + (vatPercent / 100m)));
            var vat = MoneyMath.Round(afterDiscount - net);
            return new LineCalculation(gross, discount, net, vat, afterDiscount);
        }
        else
        {
            var vat = MoneyMath.Round(afterDiscount * (vatPercent / 100m));
            var total = MoneyMath.Round(afterDiscount + vat);
            return new LineCalculation(gross, discount, afterDiscount, vat, total);
        }
    }
}
