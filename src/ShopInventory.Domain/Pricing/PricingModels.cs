namespace ShopInventory.Domain.Pricing;

/// <summary>
/// Priced cart line passed into an <see cref="IDiscountStrategy"/>.
/// </summary>
public sealed record DiscountLineItem(
    Guid ProductId,
    string Sku,
    string Name,
    long UnitPriceKobo,
    int Quantity)
{
    public long LineTotalKobo => UnitPriceKobo * Quantity;
}

/// <summary>
/// Full cart context evaluated by a checkout discount strategy.
/// </summary>
public sealed record DiscountContext(
    IReadOnlyList<DiscountLineItem> Items,
    long SubtotalKobo);

/// <summary>
/// Result produced by a discount strategy before final VAT and total computation.
/// </summary>
public sealed record DiscountOutcome(
    long DiscountKobo,
    string AppliedSummary);

/// <summary>
/// Complete checkout pricing breakdown (Subtotal - Discount + 7.5% VAT = Total).
/// </summary>
public sealed record PricingBreakdown(
    string StrategyCode,
    string StrategyName,
    string DiscountSummary,
    long SubtotalKobo,
    long DiscountKobo,
    long NetAfterDiscountKobo,
    long VatKobo,
    long TotalKobo);
