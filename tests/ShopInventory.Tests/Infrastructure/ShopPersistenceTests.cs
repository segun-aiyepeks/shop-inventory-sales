using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing.Strategies;
using ShopInventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ShopInventory.Tests.Infrastructure;

public sealed class ShopPersistenceTests
{
    [Fact]
    public async Task MigrationsMatchCurrentModel_WithZeroPendingChanges()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAsync();
        await using ShopInventoryDbContext db = harness.CreateDbContext();

        Assert.False(db.Database.HasPendingModelChanges());
        IEnumerable<string> applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains("20261207174000_InitialCreate", applied);
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndAdvancesBothSkuAndReceiptSequences()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAsync(seedInitialData: true);
        await using ShopInventoryDbContext db = harness.CreateDbContext();

        // Calling seeder twice must not duplicate products or sales
        await ShopInventorySeeder.SeedIfEmptyAsync(db);

        IInventoryService inventory = harness.CreateInventoryService(db);
        ISalesService sales = harness.CreateSalesService(db);

        IReadOnlyList<ProductDto> products = await inventory.GetProductsAsync(includeDiscontinued: true);
        IReadOnlyList<SaleDto> receipts = await sales.GetSalesAsync();

        Assert.Equal(10, products.Count);
        Assert.Equal(2, receipts.Count);

        ShopResult<ProductDto> nextProduct = await inventory.CreateProductAsync(
            new CreateProductRequest("Indomie Onion Chicken Carton", ProductCategory.Groceries, 12800m, 20, 5));
        Assert.True(nextProduct.IsSuccess);
        Assert.Equal("SKU-0011", nextProduct.Value!.Sku);

        ShopResult<SaleDto> nextSale = await sales.CompleteCheckoutAsync(
            new CheckoutRequest(
                [new(nextProduct.Value.Id, 1)],
                NoDiscountStrategy.StrategyCode,
                PaymentMethod.Cash,
                "Walk-in"));
        Assert.True(nextSale.IsSuccess);
        Assert.Equal("RCP-0003", nextSale.Value!.ReceiptNumber);
    }
}
