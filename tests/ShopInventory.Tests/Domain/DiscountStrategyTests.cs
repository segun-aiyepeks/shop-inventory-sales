using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Pricing.Strategies;

namespace ShopInventory.Tests.Domain;

public sealed class DiscountStrategyTests
{
    private static readonly Guid ProductA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    private static readonly Guid ProductB = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");

    [Fact]
    public void NoDiscountAndPercentageStrategies_CalculateExpectedAmounts()
    {
        IReadOnlyList<DiscountLineItem> items =
        [
            new(ProductA, "SKU-0001", "Peak Milk", 480_000L, 2) // ₦9,600.00 subtotal
        ];

        PricingBreakdown none = CheckoutPricer.Price(items, new NoDiscountStrategy());
        Assert.Equal(960_000L, none.SubtotalKobo);
        Assert.Equal(0L, none.DiscountKobo);
        Assert.Equal(72_000L, none.VatKobo); // 7.5% of 960,000
        Assert.Equal(1_032_000L, none.TotalKobo);

        PricingBreakdown pct10 = CheckoutPricer.Price(items, new PercentageDiscountStrategy());
        Assert.Equal(96_000L, pct10.DiscountKobo);
        Assert.Equal(864_000L, pct10.NetAfterDiscountKobo);
        Assert.Equal(64_800L, pct10.VatKobo); // 7.5% of 864,000
        Assert.Equal(928_800L, pct10.TotalKobo);
    }

    [Fact]
    public void FixedVoucherStrategy_ClampsAtSubtotalSoTotalIsNeverNegative()
    {
        IReadOnlyList<DiscountLineItem> smallCart =
        [
            new(ProductA, "SKU-0008", "Detergent", 150_000L, 1) // ₦1,500 < ₦2,000 voucher
        ];

        PricingBreakdown small = CheckoutPricer.Price(smallCart, new FixedAmountDiscountStrategy());
        Assert.Equal(150_000L, small.SubtotalKobo);
        Assert.Equal(150_000L, small.DiscountKobo);
        Assert.Equal(0L, small.NetAfterDiscountKobo);
        Assert.Equal(0L, small.VatKobo);
        Assert.Equal(0L, small.TotalKobo);
    }

    [Theory]
    [InlineData(2_499_900L, 0L)]      // < ₦25,000 -> 0%
    [InlineData(2_500_000L, 125_000L)] // ₦25,000 -> 5% (₦1,250)
    [InlineData(4_999_900L, 249_995L)] // < ₦50,000 -> 5%
    [InlineData(5_000_000L, 500_000L)] // ₦50,000 -> 10% (₦5,000)
    public void BulkThresholdStrategy_AppliesTieredPercentagesAtExactBoundaries(
        long unitPriceKobo,
        long expectedDiscountKobo)
    {
        IReadOnlyList<DiscountLineItem> items =
        [
            new(ProductA, "SKU-0005", "Power Bank", unitPriceKobo, 1)
        ];

        PricingBreakdown breakdown = CheckoutPricer.Price(items, new BulkThresholdDiscountStrategy());
        Assert.Equal(expectedDiscountKobo, breakdown.DiscountKobo);
    }

    [Fact]
    public void BuyTwoGetOneFreeStrategy_MakesEveryThirdUnitPerSkuFree()
    {
        IReadOnlyList<DiscountLineItem> items =
        [
            new(ProductA, "SKU-0001", "Peak Milk", 480_000L, 7),  // 2 free (960,000)
            new(ProductB, "SKU-0002", "Semovita", 750_000L, 2)    // 0 free
        ];

        PricingBreakdown breakdown = CheckoutPricer.Price(items, new BuyTwoGetOneFreeStrategy());
        Assert.Equal(960_000L, breakdown.DiscountKobo);
        Assert.Equal(4_860_000L - 960_000L, breakdown.NetAfterDiscountKobo);
    }

    [Fact]
    public void CheckoutPricer_ClampsOutOfRangeCustomStrategyDiscount()
    {
        IReadOnlyList<DiscountLineItem> items =
        [
            new(ProductA, "SKU-0001", "Milk", 100_000L, 1)
        ];

        PricingBreakdown overDiscounted = CheckoutPricer.Price(items, new OverDiscountingTestStrategy());
        Assert.Equal(100_000L, overDiscounted.DiscountKobo);
        Assert.Equal(0L, overDiscounted.TotalKobo);

        PricingBreakdown negativeDiscounted = CheckoutPricer.Price(items, new NegativeDiscountTestStrategy());
        Assert.Equal(0L, negativeDiscounted.DiscountKobo);
        Assert.Equal(107_500L, negativeDiscounted.TotalKobo);
    }

    private sealed class OverDiscountingTestStrategy : IDiscountStrategy
    {
        public string Code => "OVER";
        public string DisplayName => "Over";
        public string Description => "Test";
        public DiscountOutcome Calculate(DiscountContext context) => new(999_999_999L, "Too big");
    }

    private sealed class NegativeDiscountTestStrategy : IDiscountStrategy
    {
        public string Code => "NEG";
        public string DisplayName => "Negative";
        public string Description => "Test";
        public DiscountOutcome Calculate(DiscountContext context) => new(-50_000L, "Invalid");
    }
}
