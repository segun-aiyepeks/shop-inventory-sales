using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Domain.Pricing;

/// <summary>
/// Combines a selected <see cref="IDiscountStrategy"/> with defensive bounds and 7.5% Nigerian VAT.
/// </summary>
public static class CheckoutPricer
{
    public static PricingBreakdown Price(
        IReadOnlyList<DiscountLineItem> items,
        IDiscountStrategy strategy)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(strategy);

        long subtotalKobo = 0L;
        foreach (DiscountLineItem item in items)
        {
            subtotalKobo += item.LineTotalKobo;
        }

        var context = new DiscountContext(items, subtotalKobo);
        DiscountOutcome rawOutcome = strategy.Calculate(context);

        long boundedDiscount = Math.Clamp(rawOutcome.DiscountKobo, 0L, Math.Max(0L, subtotalKobo));
        long netAfterDiscount = Math.Max(0L, subtotalKobo - boundedDiscount);
        long vatKobo = MoneyMath.CalculateVatKobo(netAfterDiscount);
        long totalKobo = netAfterDiscount + vatKobo;

        return new PricingBreakdown(
            strategy.Code,
            strategy.DisplayName,
            rawOutcome.AppliedSummary,
            subtotalKobo,
            boundedDiscount,
            netAfterDiscount,
            vatKobo,
            totalKobo);
    }
}
