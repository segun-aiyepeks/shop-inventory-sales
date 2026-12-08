using ShopInventory.Domain.Entities;

namespace ShopInventory.Application.Abstractions;

/// <summary>
/// Persistence boundary for retail catalog products.
/// </summary>
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(bool includeInactive, CancellationToken ct = default);

    Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    Task<bool> AnyAsync(CancellationToken ct = default);

    Task<Product> AddWithGeneratedSkuAsync(
        Func<string, Product> productFactory,
        CancellationToken ct = default);

    Task UpdateAsync(Product product, CancellationToken ct = default);
}
