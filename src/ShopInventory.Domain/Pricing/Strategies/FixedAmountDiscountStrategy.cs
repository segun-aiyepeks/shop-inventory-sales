namespace ShopInventory.Domain.Pricing.Strategies;

/// <summary>
/// Flat ₦2,000 promotional voucher clamped so the discount never exceeds subtotal.
/// </summary>
public sealed class FixedAmountDiscountStrategy : IDiscountStrategy
{
    public const string StrategyCode = "VOUCHER2000";
    public const long VoucherKobo = 200_000L;

    public string Code => StrategyCode;

    public string DisplayName => "₦2,000 Promo Voucher";

    public string Description => "₦2,000.00 flat deduction (capped at subtotal).";

    public DiscountOutcome Calculate(DiscountContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.SubtotalKobo <= 0L || context.Items.Count == 0)
        {
            return new DiscountOutcome(0L, "Add items to redeem ₦2,000.00 voucher");
        }

        long discount = Math.Min(context.SubtotalKobo, VoucherKobo);
        return new DiscountOutcome(discount, "₦2,000.00 voucher applied");
    }
}
