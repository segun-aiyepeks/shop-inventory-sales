namespace ShopInventory.Domain.Pricing.Strategies;

/// <summary>
/// Multi-buy promotion: every 3rd unit of any single SKU in the basket is free.
/// </summary>
public sealed class BuyTwoGetOneFreeStrategy : IDiscountStrategy
{
    public const string StrategyCode = "B2G1";

    public string Code => StrategyCode;

    public string DisplayName => "Buy 2 Get 1 Free";

    public string Description => "Every 3rd unit of any single SKU in the cart is free.";

    public DiscountOutcome Calculate(DiscountContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.SubtotalKobo <= 0L || context.Items.Count == 0)
        {
            return new DiscountOutcome(0L, "Need Qty ≥ 3 of a SKU for free unit");
        }

        long discount = 0L;
        foreach (DiscountLineItem item in context.Items)
        {
            if (item.Quantity >= 3 && item.UnitPriceKobo > 0L)
            {
                discount += (item.Quantity / 3L) * item.UnitPriceKobo;
            }
        }

        return discount > 0L
            ? new DiscountOutcome(discount, "Every 3rd matching unit free")
            : new DiscountOutcome(0L, "Need Qty ≥ 3 of a SKU for free unit");
    }
}
