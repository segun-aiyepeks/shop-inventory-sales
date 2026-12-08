using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing;

namespace ShopInventory.Application.Models;

/// <summary>
/// Storefront metadata displayed in the UI header and issued receipts.
/// </summary>
public sealed record ShopStoreProfile(
    string AppBrandName,
    string ShopName,
    string ShopBranch)
{
    public static ShopStoreProfile Default { get; } =
        new("KoboTill", "EkoFresh Supermarket", "Victoria Island, Lagos");
}

public sealed record ProductDto(
    Guid Id,
    string Sku,
    string Name,
    ProductCategory Category,
    long UnitPriceKobo,
    int StockQuantity,
    int ReorderLevel,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record SaleLineItemDto(
    Guid Id,
    Guid ProductId,
    string SkuSnapshot,
    string ProductNameSnapshot,
    long UnitPriceKoboSnapshot,
    int Quantity,
    long LineTotalKobo);

public sealed record SaleDto(
    Guid Id,
    string ReceiptNumber,
    string? CustomerName,
    PaymentMethod PaymentMethod,
    string DiscountStrategyCode,
    string DiscountStrategyName,
    string DiscountDescription,
    long SubtotalKobo,
    long DiscountKobo,
    long VatKobo,
    long TotalKobo,
    SaleStatus Status,
    DateTime CreatedAtUtc,
    DateTime? VoidedAtUtc,
    IReadOnlyList<SaleLineItemDto> Items);

public sealed record DiscountStrategyDto(
    string Code,
    string DisplayName,
    string Description);

public sealed record CartPricingPreviewDto(
    string StrategyCode,
    string StrategyName,
    string DiscountSummary,
    long SubtotalKobo,
    long DiscountKobo,
    long NetAfterDiscountKobo,
    long VatKobo,
    long TotalKobo);

public sealed record CreateProductRequest(
    string Name,
    ProductCategory Category,
    decimal UnitPriceNaira,
    int StockQuantity,
    int ReorderLevel);

public sealed record UpdateProductRequest(
    Guid ProductId,
    string Name,
    ProductCategory Category,
    decimal UnitPriceNaira,
    int StockQuantity,
    int ReorderLevel);

public sealed record CheckoutLineRequest(
    Guid ProductId,
    int Quantity);

public sealed record CheckoutRequest(
    IReadOnlyList<CheckoutLineRequest> Lines,
    string DiscountStrategyCode,
    PaymentMethod PaymentMethod,
    string? CustomerName);

public static class ShopMappings
{
    public static ProductDto ToDto(this Product product) =>
        new(
            product.Id,
            product.Sku,
            product.Name,
            product.Category,
            product.UnitPriceKobo,
            product.StockQuantity,
            product.ReorderLevel,
            product.IsActive,
            product.CreatedAtUtc,
            product.UpdatedAtUtc);

    public static SaleLineItemDto ToDto(this SaleLineItem item) =>
        new(
            item.Id,
            item.ProductId,
            item.SkuSnapshot,
            item.ProductNameSnapshot,
            item.UnitPriceKoboSnapshot,
            item.Quantity,
            item.LineTotalKobo);

    public static SaleDto ToDto(this Sale sale) =>
        new(
            sale.Id,
            sale.ReceiptNumber,
            sale.CustomerName,
            sale.PaymentMethod,
            sale.DiscountStrategyCode,
            sale.DiscountStrategyName,
            sale.DiscountDescription,
            sale.SubtotalKobo,
            sale.DiscountKobo,
            sale.VatKobo,
            sale.TotalKobo,
            sale.Status,
            sale.CreatedAtUtc,
            sale.VoidedAtUtc,
            sale.Items.Select(i => i.ToDto()).ToArray());

    public static CartPricingPreviewDto ToPreviewDto(this PricingBreakdown breakdown) =>
        new(
            breakdown.StrategyCode,
            breakdown.StrategyName,
            breakdown.DiscountSummary,
            breakdown.SubtotalKobo,
            breakdown.DiscountKobo,
            breakdown.NetAfterDiscountKobo,
            breakdown.VatKobo,
            breakdown.TotalKobo);
}
