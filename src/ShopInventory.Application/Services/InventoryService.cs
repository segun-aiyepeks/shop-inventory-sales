using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Rules;

namespace ShopInventory.Application.Services;

/// <summary>
/// Application service orchestrating retail inventory queries, SKU creation, edits, restocks, and soft-discontinuation.
/// </summary>
public sealed class InventoryService : IInventoryService
{
    private readonly IProductRepository _repository;
    private readonly TimeProvider _timeProvider;

    public InventoryService(IProductRepository repository, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<ProductDto>> GetProductsAsync(
        bool includeDiscontinued,
        CancellationToken ct = default)
    {
        IReadOnlyList<Product> products = await _repository.GetAllAsync(includeDiscontinued, ct);
        return products
            .OrderByDescending(p => p.IsActive)
            .ThenBy(p => p.Sku, StringComparer.Ordinal)
            .Select(p => p.ToDto())
            .ToArray();
    }

    public async Task<ShopResult<ProductDto>> CreateProductAsync(
        CreateProductRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        (string trimmedName, long unitPriceKobo, IReadOnlyDictionary<string, string> errors) =
            Product.ValidateFields(request.Name, request.UnitPriceNaira, request.StockQuantity, request.ReorderLevel);

        if (errors.Count > 0)
        {
            return ShopResult<ProductDto>.ValidationFailure(errors);
        }

        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        Product created = await _repository.AddWithGeneratedSkuAsync(
            sku => Product.Create(
                sku,
                trimmedName,
                request.Category,
                unitPriceKobo,
                request.StockQuantity,
                request.ReorderLevel,
                utcNow),
            ct);

        return ShopResult<ProductDto>.Success(created.ToDto());
    }

    public async Task<ShopResult<ProductDto>> UpdateProductAsync(
        UpdateProductRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        (_, _, IReadOnlyDictionary<string, string> errors) =
            Product.ValidateFields(request.Name, request.UnitPriceNaira, request.StockQuantity, request.ReorderLevel);

        if (errors.Count > 0)
        {
            return ShopResult<ProductDto>.ValidationFailure(errors);
        }

        Product? product = await _repository.GetByIdAsync(request.ProductId, ct);
        if (product is null)
        {
            return ShopResult<ProductDto>.NotFound("Product was not found.");
        }

        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        DomainRuleResult ruleResult = product.UpdateDetails(
            request.Name,
            request.Category,
            request.UnitPriceNaira,
            request.StockQuantity,
            request.ReorderLevel,
            utcNow);

        if (!ruleResult.IsAllowed)
        {
            return ShopResult<ProductDto>.FromDomainFailure(ruleResult);
        }

        await _repository.UpdateAsync(product, ct);
        return ShopResult<ProductDto>.Success(product.ToDto());
    }

    public async Task<ShopResult<ProductDto>> RestockAsync(
        Guid productId,
        int quantityToAdd,
        CancellationToken ct = default)
    {
        if (quantityToAdd < 1)
        {
            return ShopResult<ProductDto>.ValidationFailure("QuantityToAdd", "Restock quantity must be at least 1");
        }

        Product? product = await _repository.GetByIdAsync(productId, ct);
        if (product is null)
        {
            return ShopResult<ProductDto>.NotFound("Product was not found.");
        }

        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        DomainRuleResult ruleResult = product.Restock(quantityToAdd, utcNow);
        if (!ruleResult.IsAllowed)
        {
            return ShopResult<ProductDto>.FromDomainFailure(ruleResult);
        }

        await _repository.UpdateAsync(product, ct);
        return ShopResult<ProductDto>.Success(product.ToDto());
    }

    public async Task<ShopResult<ProductDto>> SetActiveAsync(
        Guid productId,
        bool isActive,
        CancellationToken ct = default)
    {
        Product? product = await _repository.GetByIdAsync(productId, ct);
        if (product is null)
        {
            return ShopResult<ProductDto>.NotFound("Product was not found.");
        }

        DateTime utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        product.SetActive(isActive, utcNow);
        await _repository.UpdateAsync(product, ct);
        return ShopResult<ProductDto>.Success(product.ToDto());
    }
}
