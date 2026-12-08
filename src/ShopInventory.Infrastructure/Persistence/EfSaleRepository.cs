using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Rules;

namespace ShopInventory.Infrastructure.Persistence;

/// <summary>
/// EF Core + SQLite implementation of <see cref="ISaleRepository"/> providing atomic checkout and void transactions.
/// </summary>
public sealed class EfSaleRepository : ISaleRepository
{
    private const string ReceiptSequenceKey = "RCP";

    private readonly ShopInventoryDbContext _dbContext;

    public EfSaleRepository(ShopInventoryDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Sale>> GetAllAsync(CancellationToken ct = default) =>
        await _dbContext.Sales
            .AsNoTracking()
            .Include(s => s.Items)
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<Sale?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        _dbContext.ChangeTracker.Clear();
        return await _dbContext.Sales
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<ShopResult<Sale>> CompleteSaleAtomicallyAsync(
        IReadOnlyCollection<Guid> productIds,
        Func<string, IReadOnlyDictionary<Guid, Product>, ShopResult<Sale>> saleBuilder,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(productIds);
        ArgumentNullException.ThrowIfNull(saleBuilder);

        _dbContext.ChangeTracker.Clear();
        await using IDbContextTransaction transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        List<Product> products = await _dbContext.Products
            .Where(p => productIds.Contains(p.Id))
            .ToListAsync(ct);

        CodeSequence? sequence = await _dbContext.CodeSequences
            .FirstOrDefaultAsync(s => s.Key == ReceiptSequenceKey, ct);

        if (sequence is null)
        {
            sequence = new CodeSequence { Key = ReceiptSequenceKey, LastNumber = 0 };
            _dbContext.CodeSequences.Add(sequence);
        }

        sequence.LastNumber += 1;
        string receiptNumber = $"RCP-{sequence.LastNumber:D4}";

        IReadOnlyDictionary<Guid, Product> byId = products.ToDictionary(p => p.Id);
        ShopResult<Sale> buildResult = saleBuilder(receiptNumber, byId);
        if (!buildResult.IsSuccess)
        {
            await transaction.RollbackAsync(ct);
            _dbContext.ChangeTracker.Clear();
            return buildResult;
        }

        _dbContext.Sales.Add(buildResult.Value!);
        await _dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return buildResult;
    }

    public async Task<ShopResult<Sale>> VoidSaleAtomicallyAsync(
        Guid saleId,
        DateTime utcNow,
        CancellationToken ct = default)
    {
        _dbContext.ChangeTracker.Clear();
        await using IDbContextTransaction transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        Sale? sale = await _dbContext.Sales
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == saleId, ct);

        if (sale is null)
        {
            await transaction.RollbackAsync(ct);
            return ShopResult<Sale>.NotFound("Receipt was not found.");
        }

        DomainRuleResult voidResult = sale.Void(utcNow);
        if (!voidResult.IsAllowed)
        {
            await transaction.RollbackAsync(ct);
            _dbContext.ChangeTracker.Clear();
            return ShopResult<Sale>.FromDomainFailure(voidResult);
        }

        Guid[] productIds = sale.Items.Select(i => i.ProductId).Distinct().ToArray();
        Dictionary<Guid, Product> productsById = await _dbContext.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        foreach (SaleLineItem line in sale.Items)
        {
            if (productsById.TryGetValue(line.ProductId, out Product? product))
            {
                DomainRuleResult restoreResult = product.RestoreStockFromVoid(line.Quantity, utcNow);
                if (!restoreResult.IsAllowed)
                {
                    await transaction.RollbackAsync(ct);
                    _dbContext.ChangeTracker.Clear();
                    return ShopResult<Sale>.FromDomainFailure(restoreResult);
                }
            }
        }

        await _dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return ShopResult<Sale>.Success(sale);
    }
}
