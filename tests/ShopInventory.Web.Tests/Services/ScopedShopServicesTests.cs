using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopInventory.Application;
using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing.Strategies;
using ShopInventory.Infrastructure.Persistence;
using ShopInventory.Web.Services;

namespace ShopInventory.Web.Tests.Services;

public sealed class ScopedShopServicesTests
{
    [Fact]
    public async Task ScopedInventoryAndSalesServices_ExecuteAcrossFreshDbContextScopes()
    {
        await using SqliteConnection connection = new("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddDbContext<ShopInventoryDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IProductRepository, EfProductRepository>();
        services.AddScoped<ISaleRepository, EfSaleRepository>();
        services.AddApplication();

        await using ServiceProvider provider = services.BuildServiceProvider();

        await using (AsyncServiceScope initScope = provider.CreateAsyncScope())
        {
            ShopInventoryDbContext db = initScope.ServiceProvider.GetRequiredService<ShopInventoryDbContext>();
            await db.Database.MigrateAsync();
        }

        IServiceScopeFactory scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
        IDiscountStrategyResolver resolver = provider.GetRequiredService<IDiscountStrategyResolver>();

        var scopedInventory = new ScopedInventoryService(scopeFactory);
        var scopedSales = new ScopedSalesService(scopeFactory, resolver);

        Assert.Equal(5, scopedSales.GetDiscountStrategies().Count);

        ShopResult<ProductDto> created = await scopedInventory.CreateProductAsync(
            new CreateProductRequest("Golden Penny Semovita 5kg", ProductCategory.Groceries, 7500m, 10, 3));
        Assert.True(created.IsSuccess);

        ShopResult<CartPricingPreviewDto> preview = await scopedSales.PreviewCheckoutAsync(
            [new CheckoutLineRequest(created.Value!.Id, 2)],
            PercentageDiscountStrategy.StrategyCode);
        Assert.True(preview.IsSuccess);
        Assert.Equal(150_000L, preview.Value!.DiscountKobo);

        ShopResult<SaleDto> sale = await scopedSales.CompleteCheckoutAsync(
            new CheckoutRequest(
                [new CheckoutLineRequest(created.Value.Id, 2)],
                PercentageDiscountStrategy.StrategyCode,
                PaymentMethod.CardPos,
                "Ada"));
        Assert.True(sale.IsSuccess);
        Assert.Equal("RCP-0001", sale.Value!.ReceiptNumber);

        ShopResult<SaleDto> voided = await scopedSales.VoidSaleAsync(sale.Value.Id);
        Assert.True(voided.IsSuccess);
        Assert.Equal(SaleStatus.Voided, voided.Value!.Status);

        ProductDto reloaded = Assert.Single(await scopedInventory.GetProductsAsync(includeDiscontinued: false));
        Assert.Equal(10, reloaded.StockQuantity);
    }
}
