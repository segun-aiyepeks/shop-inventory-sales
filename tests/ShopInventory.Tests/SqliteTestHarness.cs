using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Services;
using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Pricing.Strategies;
using ShopInventory.Infrastructure.Persistence;

namespace ShopInventory.Tests;

internal sealed class SqliteTestHarness : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private SqliteTestHarness(SqliteConnection connection)
    {
        _connection = connection;
    }

    public static async Task<SqliteTestHarness> CreateAsync(bool seedInitialData = false)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var harness = new SqliteTestHarness(connection);
        await using ShopInventoryDbContext dbContext = harness.CreateDbContext();
        await dbContext.Database.MigrateAsync();

        if (seedInitialData)
        {
            await ShopInventorySeeder.SeedIfEmptyAsync(dbContext);
        }

        return harness;
    }

    public ShopInventoryDbContext CreateDbContext()
    {
        DbContextOptions<ShopInventoryDbContext> options = new DbContextOptionsBuilder<ShopInventoryDbContext>()
            .UseSqlite(_connection)
            .Options;

        return new ShopInventoryDbContext(options);
    }

    public IInventoryService CreateInventoryService(
        ShopInventoryDbContext dbContext,
        TimeProvider? timeProvider = null) =>
        new InventoryService(new EfProductRepository(dbContext), timeProvider ?? TimeProvider.System);

    public ISalesService CreateSalesService(
        ShopInventoryDbContext dbContext,
        TimeProvider? timeProvider = null) =>
        new SalesService(
            new EfProductRepository(dbContext),
            new EfSaleRepository(dbContext),
            CreateStrategyResolver(),
            timeProvider ?? TimeProvider.System);

    public static IDiscountStrategyResolver CreateStrategyResolver() =>
        new DiscountStrategyResolver(
        [
            new NoDiscountStrategy(),
            new PercentageDiscountStrategy(),
            new FixedAmountDiscountStrategy(),
            new BulkThresholdDiscountStrategy(),
            new BuyTwoGetOneFreeStrategy()
        ]);

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }
}
