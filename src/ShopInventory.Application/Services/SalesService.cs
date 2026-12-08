using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Rules;

namespace ShopInventory.Application.Services;

/// <summary>
/// Orchestrates POS checkout pricing via <see cref="IDiscountStrategyResolver"/>, atomic stock deductions, and voids.
/// </summary>
public sealed class SalesService : ISalesService
{
    private readonly IProductRepository _productRepository;
    private readonly ISaleRepository _saleRepository;
    private readonly IDiscountStrategyResolver _strategyResolver;
    private readonly TimeProvider _timeProvider;

    public SalesService(
        IProductRepository productRepository,
        ISaleRepository saleRepository,
        IDiscountStrategyResolver strategyResolver,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(productRepository);
        ArgumentNullException.ThrowIfNull(saleRepository);
        ArgumentNullException.ThrowIfNull(strategyResolver);

        _productRepository = productRepository;
        _saleRepository = saleRepository;
        _strategyResolver = strategyResolver;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public IReadOnlyList<DiscountStrategyDto> GetDiscountStrategies() =>
        _strategyResolver.GetAvailableStrategies();

    public async Task<ShopResult<CartPricingPreviewDto>> PreviewCheckoutAsync(
        IReadOnlyList<CheckoutLineRequest> lines,
        string? discountStrategyCode,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(lines);

        IDiscountStrategy? strategy = _strategyResolver.Resolve(discountStrategyCode);
        if (strategy is null)
        {
            return ShopResult<CartPricingPreviewDto>.InvalidStrategy();
        }

        if (lines.Count == 0)
        {
            PricingBreakdown emptyBreakdown = CheckoutPricer.Price([], strategy);
            return ShopResult<CartPricingPreviewDto>.Success(emptyBreakdown.ToPreviewDto());
        }

        ShopResult<IReadOnlyList<CheckoutLineRequest>> consolidatedResult = ConsolidateLines(lines);
        if (!consolidatedResult.IsSuccess)
        {
            return consolidatedResult.MapFailure<CartPricingPreviewDto>();
        }

        IReadOnlyList<CheckoutLineRequest> consolidated = consolidatedResult.Value!;
        Guid[] productIds = consolidated.Select(l => l.ProductId).ToArray();
        IReadOnlyDictionary<Guid, Product> productsById = await _productRepository.GetByIdsAsync(productIds, ct);

        List<DiscountLineItem> pricingItems = [];
        foreach (CheckoutLineRequest line in consolidated)
        {
            if (!productsById.TryGetValue(line.ProductId, out Product? product))
            {
                return ShopResult<CartPricingPreviewDto>.NotFound("Product was not found.");
            }

            pricingItems.Add(new DiscountLineItem(
                product.Id,
                product.Sku,
                product.Name,
                product.UnitPriceKobo,
                line.Quantity));
        }

        PricingBreakdown breakdown = CheckoutPricer.Price(pricingItems, strategy);
        return ShopResult<CartPricingPreviewDto>.Success(breakdown.ToPreviewDto());
    }

    public async Task<ShopResult<SaleDto>> CompleteCheckoutAsync(
        CheckoutRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Lines.Count == 0)
        {
            return ShopResult<SaleDto>.EmptyCart();
        }

        (string? normalizedCustomer, string? customerError) = Sale.ValidateCustomerName(request.CustomerName);
        if (customerError is not null)
        {
            return ShopResult<SaleDto>.ValidationFailure(nameof(CheckoutRequest.CustomerName), customerError);
        }

        IDiscountStrategy? strategy = _strategyResolver.Resolve(request.DiscountStrategyCode);
        if (strategy is null)
        {
            return ShopResult<SaleDto>.InvalidStrategy();
        }

        ShopResult<IReadOnlyList<CheckoutLineRequest>> consolidatedResult = ConsolidateLines(request.Lines);
        if (!consolidatedResult.IsSuccess)
        {
            return consolidatedResult.MapFailure<SaleDto>();
        }

        IReadOnlyList<CheckoutLineRequest> consolidated = consolidatedResult.Value!;
        Guid[] productIds = consolidated.Select(l => l.ProductId).ToArray();
        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        ShopResult<Sale> saleResult = await _saleRepository.CompleteSaleAtomicallyAsync(
            productIds,
            (receiptNumber, productsById) =>
            {
                Guid saleId = Guid.NewGuid();
                List<DiscountLineItem> pricingItems = [];
                List<SaleLineItem> saleItems = [];

                foreach (CheckoutLineRequest line in consolidated)
                {
                    if (!productsById.TryGetValue(line.ProductId, out Product? product))
                    {
                        return ShopResult<Sale>.NotFound("Product was not found.");
                    }

                    DomainRuleResult deductResult = product.DeductStock(line.Quantity, utcNow);
                    if (!deductResult.IsAllowed)
                    {
                        return ShopResult<Sale>.FromDomainFailure(deductResult);
                    }

                    pricingItems.Add(new DiscountLineItem(
                        product.Id,
                        product.Sku,
                        product.Name,
                        product.UnitPriceKobo,
                        line.Quantity));

                    saleItems.Add(SaleLineItem.Create(
                        saleId,
                        product.Id,
                        product.Sku,
                        product.Name,
                        product.UnitPriceKobo,
                        line.Quantity));
                }

                PricingBreakdown pricing = CheckoutPricer.Price(pricingItems, strategy);
                Sale sale = Sale.Create(
                    receiptNumber,
                    normalizedCustomer,
                    request.PaymentMethod,
                    pricing,
                    saleItems,
                    utcNow,
                    id: saleId);

                return ShopResult<Sale>.Success(sale);
            },
            ct);

        return saleResult.IsSuccess
            ? ShopResult<SaleDto>.Success(saleResult.Value!.ToDto())
            : saleResult.MapFailure<SaleDto>();
    }

    public async Task<IReadOnlyList<SaleDto>> GetSalesAsync(CancellationToken ct = default)
    {
        IReadOnlyList<Sale> sales = await _saleRepository.GetAllAsync(ct);
        return sales
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => s.ToDto())
            .ToArray();
    }

    public async Task<ShopResult<SaleDto>> VoidSaleAsync(Guid saleId, CancellationToken ct = default)
    {
        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        ShopResult<Sale> result = await _saleRepository.VoidSaleAtomicallyAsync(saleId, utcNow, ct);
        return result.IsSuccess
            ? ShopResult<SaleDto>.Success(result.Value!.ToDto())
            : result.MapFailure<SaleDto>();
    }

    private static ShopResult<IReadOnlyList<CheckoutLineRequest>> ConsolidateLines(
        IReadOnlyList<CheckoutLineRequest> lines)
    {
        var totalsByProduct = new Dictionary<Guid, int>();
        var orderedIds = new List<Guid>();

        foreach (CheckoutLineRequest line in lines)
        {
            if (line.ProductId == Guid.Empty)
            {
                return ShopResult<IReadOnlyList<CheckoutLineRequest>>.ValidationFailure(
                    nameof(CheckoutLineRequest.ProductId),
                    "Product ID is invalid.");
            }

            if (line.Quantity < 1)
            {
                return ShopResult<IReadOnlyList<CheckoutLineRequest>>.ValidationFailure(
                    nameof(CheckoutLineRequest.Quantity),
                    "Item quantity must be at least 1.");
            }

            if (totalsByProduct.TryGetValue(line.ProductId, out int existingQty))
            {
                totalsByProduct[line.ProductId] = existingQty + line.Quantity;
            }
            else
            {
                totalsByProduct[line.ProductId] = line.Quantity;
                orderedIds.Add(line.ProductId);
            }
        }

        CheckoutLineRequest[] consolidated = orderedIds
            .Select(id => new CheckoutLineRequest(id, totalsByProduct[id]))
            .ToArray();

        return ShopResult<IReadOnlyList<CheckoutLineRequest>>.Success(consolidated);
    }
}
