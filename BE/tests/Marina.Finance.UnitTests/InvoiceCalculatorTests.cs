using Marina.Modules.Finance.Domain;
using Marina.SharedKernel;
using Xunit;

namespace Marina.Finance.UnitTests;

public sealed class InvoiceCalculatorTests
{
    [Fact]
    public void CalculateLine_TaxExclusive_ComputesNetVatAndTotal()
    {
        var calc = InvoiceCalculator.CalculateLine(
            quantity: 1m,
            unitPrice: 200m,
            discountAmount: 20m,
            vatPercent: 15m,
            pricesIncludeTax: false);

        Assert.Equal(200.00m, calc.GrossAmount);
        Assert.Equal(20.00m, calc.DiscountAmount);
        Assert.Equal(180.00m, calc.NetAmount);
        Assert.Equal(27.00m, calc.VatAmount);
        Assert.Equal(207.00m, calc.LineTotal);
    }

    [Fact]
    public void CalculateLine_TaxInclusive_ExtractsNetAndVat()
    {
        var calc = InvoiceCalculator.CalculateLine(
            quantity: 1m,
            unitPrice: 230m,
            discountAmount: 0m,
            vatPercent: 15m,
            pricesIncludeTax: true);

        Assert.Equal(230.00m, calc.GrossAmount);
        Assert.Equal(200.00m, calc.NetAmount);
        Assert.Equal(30.00m, calc.VatAmount);
        Assert.Equal(230.00m, calc.LineTotal);
    }

    [Fact]
    public void CalculateLine_DiscountExceedingGross_IsCappedAtGross()
    {
        var calc = InvoiceCalculator.CalculateLine(
            quantity: 2m,
            unitPrice: 50m,
            discountAmount: 150m,
            vatPercent: 15m,
            pricesIncludeTax: false);

        Assert.Equal(100.00m, calc.GrossAmount);
        Assert.Equal(100.00m, calc.DiscountAmount);
        Assert.Equal(0.00m, calc.NetAmount);
        Assert.Equal(0.00m, calc.VatAmount);
        Assert.Equal(0.00m, calc.LineTotal);
    }

    [Fact]
    public void MoneyMath_Round_UsesAwayFromZero()
    {
        Assert.Equal(10.13m, MoneyMath.Round(10.125m));
        Assert.Equal(10.12m, MoneyMath.Round(10.124m));
    }
}
