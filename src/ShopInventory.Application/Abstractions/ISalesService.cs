using ShopInventory.Application.Models;
using ShopInventory.Application.Results;

namespace ShopInventory.Application.Abstractions;

/// <summary>
/// Application service managing POS pricing previews, atomic checkouts, receipts, and voids.
/// </summary>
public interface ISalesService
{
    IReadOnlyList<DiscountStrategyDto> GetDiscountStrategies();

    Task<ShopResult<CartPricingPreviewDto>> PreviewCheckoutAsync(
        IReadOnlyList<CheckoutLineRequest> lines,
        string? discountStrategyCode,
        CancellationToken ct = default);

    Task<ShopResult<SaleDto>> CompleteCheckoutAsync(CheckoutRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<SaleDto>> GetSalesAsync(CancellationToken ct = default);

    Task<ShopResult<SaleDto>> VoidSaleAsync(Guid saleId, CancellationToken ct = default);
}
