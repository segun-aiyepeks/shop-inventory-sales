using ShopInventory.Application.Models;
using ShopInventory.Application.Results;

namespace ShopInventory.Application.Abstractions;

/// <summary>
/// Application service managing store products, stock restocks, and active status.
/// </summary>
public interface IInventoryService
{
    Task<IReadOnlyList<ProductDto>> GetProductsAsync(bool includeDiscontinued, CancellationToken ct = default);

    Task<ShopResult<ProductDto>> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default);

    Task<ShopResult<ProductDto>> UpdateProductAsync(UpdateProductRequest request, CancellationToken ct = default);

    Task<ShopResult<ProductDto>> RestockAsync(Guid productId, int quantityToAdd, CancellationToken ct = default);

    Task<ShopResult<ProductDto>> SetActiveAsync(Guid productId, bool isActive, CancellationToken ct = default);
}
