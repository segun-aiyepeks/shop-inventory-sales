namespace ShopInventory.Domain.Entities;

/// <summary>
/// Immutable point-in-time line item snapshot attached to a <see cref="Sale"/>.
/// Historical receipts never change when a product's price or name changes later.
/// </summary>
public sealed class SaleLineItem
{
    private SaleLineItem()
    {
        SkuSnapshot = string.Empty;
        ProductNameSnapshot = string.Empty;
    }

    private SaleLineItem(
        Guid id,
        Guid saleId,
        Guid productId,
        string skuSnapshot,
        string productNameSnapshot,
        long unitPriceKoboSnapshot,
        int quantity,
        long lineTotalKobo)
    {
        Id = id;
        SaleId = saleId;
        ProductId = productId;
        SkuSnapshot = skuSnapshot;
        ProductNameSnapshot = productNameSnapshot;
        UnitPriceKoboSnapshot = unitPriceKoboSnapshot;
        Quantity = quantity;
        LineTotalKobo = lineTotalKobo;
    }

    public Guid Id { get; private set; }

    public Guid SaleId { get; private set; }

    public Guid ProductId { get; private set; }

    public string SkuSnapshot { get; private set; }

    public string ProductNameSnapshot { get; private set; }

    public long UnitPriceKoboSnapshot { get; private set; }

    public int Quantity { get; private set; }

    public long LineTotalKobo { get; private set; }

    public static SaleLineItem Create(
        Guid saleId,
        Guid productId,
        string skuSnapshot,
        string productNameSnapshot,
        long unitPriceKoboSnapshot,
        int quantity,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skuSnapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(productNameSnapshot);

        if (saleId == Guid.Empty)
        {
            throw new ArgumentException("Sale ID cannot be empty.", nameof(saleId));
        }

        if (productId == Guid.Empty)
        {
            throw new ArgumentException("Product ID cannot be empty.", nameof(productId));
        }

        if (unitPriceKoboSnapshot <= 0L)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPriceKoboSnapshot), "Unit price snapshot must be positive.");
        }

        if (quantity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be at least 1.");
        }

        Guid resolvedId = id ?? Guid.NewGuid();
        return new SaleLineItem(
            resolvedId,
            saleId,
            productId,
            skuSnapshot.Trim(),
            productNameSnapshot.Trim(),
            unitPriceKoboSnapshot,
            quantity,
            unitPriceKoboSnapshot * quantity);
    }
}
