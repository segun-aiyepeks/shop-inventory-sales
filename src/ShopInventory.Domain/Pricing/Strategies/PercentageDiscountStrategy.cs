using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Domain.Pricing.Strategies;

/// <summary>
/// Flat 10% promotional discount across the cart subtotal.
/// </summary>
public sealed class PercentageDiscountStrategy : IDiscountStrategy
{
    public const string StrategyCode = "PCT10";
    public const decimal DiscountRate = 0.10m;

    public string Code => StrategyCode;

    public string DisplayName => "10% Seasonal Sale";

    public string Description => "Flat 10% off the cart subtotal.";

    public DiscountOutcome Calculate(DiscountContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.SubtotalKobo <= 0L || context.Items.Count == 0)
        {
            return new DiscountOutcome(0L, "Add items to apply 10% Seasonal Sale");
        }

        long discount = MoneyMath.ApplyPercentageKobo(context.SubtotalKobo, DiscountRate);
        return new DiscountOutcome(discount, "10% Seasonal Sale applied");
    }
}
