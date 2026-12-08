using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Domain.Pricing.Strategies;

/// <summary>
/// Tiered wholesale discount: 5% at ₦25,000+ or 10% at ₦50,000+.
/// </summary>
public sealed class BulkThresholdDiscountStrategy : IDiscountStrategy
{
    public const string StrategyCode = "BULK_TIER";
    public const long Tier1ThresholdKobo = 2_500_000L;
    public const decimal Tier1Rate = 0.05m;
    public const long Tier2ThresholdKobo = 5_000_000L;
    public const decimal Tier2Rate = 0.10m;

    public string Code => StrategyCode;

    public string DisplayName => "Bulk Order Tier";

    public string Description => "5% off orders ≥ ₦25,000; 10% off orders ≥ ₦50,000.";

    public DiscountOutcome Calculate(DiscountContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.SubtotalKobo >= Tier2ThresholdKobo)
        {
            long discount = MoneyMath.ApplyPercentageKobo(context.SubtotalKobo, Tier2Rate);
            return new DiscountOutcome(discount, "10% Bulk Tier (order ≥ ₦50,000.00)");
        }

        if (context.SubtotalKobo >= Tier1ThresholdKobo)
        {
            long discount = MoneyMath.ApplyPercentageKobo(context.SubtotalKobo, Tier1Rate);
            return new DiscountOutcome(discount, "5% Bulk Tier (order ≥ ₦25,000.00)");
        }

        return new DiscountOutcome(0L, "Add items to reach ₦25,000.00 bulk tier");
    }
}
