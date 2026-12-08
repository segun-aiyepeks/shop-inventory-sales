using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopInventory.Application.Abstractions;
using ShopInventory.Domain.Entities;

namespace ShopInventory.Infrastructure.Persistence;

/// <summary>
/// EF Core + SQLite implementation of <see cref="IProductRepository"/>.
/// </summary>
public sealed class EfProductRepository : IProductRepository
{
    private const string SkuSequenceKey = "SKU";

    private readonly ShopInventoryDbContext _dbContext;

    public EfProductRepository(ShopInventoryDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(bool includeInactive, CancellationToken ct = default)
    {
        IQueryable<Product> query = _dbContext.Products.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        return await query
            .OrderBy(p => p.Sku)
            .ToListAsync(ct);
    }

    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        Product? tracked = _dbContext.Products.Local.FirstOrDefault(p => p.Id == id);
        if (tracked is not null)
        {
            _dbContext.Entry(tracked).State = EntityState.Detached;
        }

        return await _dbContext.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<IReadOnlyDictionary<Guid, Product>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Product>();
        }

        List<Product> products = await _dbContext.Products
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToListAsync(ct);

        return products.ToDictionary(p => p.Id);
    }

    public Task<bool> AnyAsync(CancellationToken ct = default) =>
        _dbContext.Products.AsNoTracking().AnyAsync(ct);

    public async Task<Product> AddWithGeneratedSkuAsync(
        Func<string, Product> productFactory,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(productFactory);

        await using IDbContextTransaction transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        CodeSequence? trackedSeq = _dbContext.CodeSequences.Local.FirstOrDefault(s => s.Key == SkuSequenceKey);
        if (trackedSeq is not null)
        {
            _dbContext.Entry(trackedSeq).State = EntityState.Detached;
        }

        CodeSequence? sequence = await _dbContext.CodeSequences
            .FirstOrDefaultAsync(s => s.Key == SkuSequenceKey, ct);

        if (sequence is null)
        {
            sequence = new CodeSequence { Key = SkuSequenceKey, LastNumber = 0 };
            _dbContext.CodeSequences.Add(sequence);
        }

        sequence.LastNumber += 1;
        string sku = $"SKU-{sequence.LastNumber:D4}";

        Product product = productFactory(sku);
        _dbContext.Products.Add(product);

        await _dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return product;
    }

    public async Task UpdateAsync(Product product, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (_dbContext.Entry(product).State == EntityState.Detached)
        {
            _dbContext.Products.Update(product);
        }

        await _dbContext.SaveChangesAsync(ct);
    }
}
