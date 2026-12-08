using ShopInventory.Application.Results;
using ShopInventory.Domain.Entities;

namespace ShopInventory.Application.Abstractions;

/// <summary>
/// Persistence boundary for sales receipts and atomic stock/void transactions.
/// </summary>
public interface ISaleRepository
{
    Task<IReadOnlyList<Sale>> GetAllAsync(CancellationToken ct = default);

    Task<Sale?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<ShopResult<Sale>> CompleteSaleAtomicallyAsync(
        IReadOnlyCollection<Guid> productIds,
        Func<string, IReadOnlyDictionary<Guid, Product>, ShopResult<Sale>> saleBuilder,
        CancellationToken ct = default);

    Task<ShopResult<Sale>> VoidSaleAtomicallyAsync(
        Guid saleId,
        DateTime utcNow,
        CancellationToken ct = default);
}
