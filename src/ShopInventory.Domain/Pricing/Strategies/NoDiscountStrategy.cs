namespace ShopInventory.Domain.Pricing.Strategies;

/// <summary>
/// Standard retail pricing strategy applying zero discount.
/// </summary>
public sealed class NoDiscountStrategy : IDiscountStrategy
{
    public const string StrategyCode = "NONE";

    public string Code => StrategyCode;

    public string DisplayName => "No Discount";

    public string Description => "Standard retail pricing (₦0.00 off).";

    public DiscountOutcome Calculate(DiscountContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new DiscountOutcome(0L, "Standard retail pricing");
    }
}
