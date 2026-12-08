using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing.Strategies;
using ShopInventory.Infrastructure.Persistence;

namespace ShopInventory.Tests.Application;

public sealed class ShopServicesTests
{
    [Fact]
    public async Task InventoryCrud_ValidatesPricesWithoutBurningSkuSequence()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAsync();
        await using ShopInventoryDbContext db = harness.CreateDbContext();
        IInventoryService inventory = harness.CreateInventoryService(db);

        // Failed create with 3 decimal places must NOT burn SKU-0001
        ShopResult<ProductDto> badPrecision = await inventory.CreateProductAsync(
            new CreateProductRequest("Sugar 1kg", ProductCategory.Groceries, 1250.555m, 10, 3));
        Assert.False(badPrecision.IsSuccess);
        Assert.Equal(ShopErrorKind.Validation, badPrecision.ErrorKind);

        ShopResult<ProductDto> created = await inventory.CreateProductAsync(
            new CreateProductRequest("  Sugar 1kg  ", ProductCategory.Groceries, 1250.50m, 10, 3));
        Assert.True(created.IsSuccess);
        Assert.Equal("SKU-0001", created.Value!.Sku);
        Assert.Equal("Sugar 1kg", created.Value.Name);
        Assert.Equal(125_050L, created.Value.UnitPriceKobo);

        ShopResult<ProductDto> restocked = await inventory.RestockAsync(created.Value.Id, 5);
        Assert.True(restocked.IsSuccess);
        Assert.Equal(15, restocked.Value!.StockQuantity);

        ShopResult<ProductDto> discontinued = await inventory.SetActiveAsync(created.Value.Id, false);
        Assert.True(discontinued.IsSuccess);
        Assert.False(discontinued.Value!.IsActive);
    }

    [Fact]
    public async Task CompleteCheckoutAsync_DeductsStockAtomically_AndRollsBackOnPartialFailure()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAsync();
        await using ShopInventoryDbContext db = harness.CreateDbContext();
        IInventoryService inventory = harness.CreateInventoryService(db);
        ISalesService sales = harness.CreateSalesService(db);

        ProductDto itemA = (await inventory.CreateProductAsync(
            new("Peak Milk", ProductCategory.Beverages, 4800m, 10, 2))).Value!;
        ProductDto itemB = (await inventory.CreateProductAsync(
            new("Power Bank", ProductCategory.Electronics, 24500m, 1, 2))).Value!;

        // Item A has enough stock (2 <= 10), Item B is short (2 > 1) -> must roll back BOTH and not burn RCP-0001
        ShopResult<SaleDto> failedCheckout = await sales.CompleteCheckoutAsync(
            new CheckoutRequest(
                [new(itemA.Id, 2), new(itemB.Id, 2)],
                PercentageDiscountStrategy.StrategyCode,
                PaymentMethod.CardPos,
                "Adaobi"));

        Assert.False(failedCheckout.IsSuccess);
        Assert.Equal(ShopErrorKind.InsufficientStock, failedCheckout.ErrorKind);

        IReadOnlyList<ProductDto> productsAfterFail = await inventory.GetProductsAsync(includeDiscontinued: false);
        Assert.Equal(10, productsAfterFail.Single(p => p.Id == itemA.Id).StockQuantity);
        Assert.Equal(1, productsAfterFail.Single(p => p.Id == itemB.Id).StockQuantity);
        Assert.Empty(await sales.GetSalesAsync());

        // Duplicate lines for itemA (2 + 1 = 3) trigger Buy 2 Get 1 Free & get RCP-0001!
        ShopResult<SaleDto> succeeded = await sales.CompleteCheckoutAsync(
            new CheckoutRequest(
                [new(itemA.Id, 2), new(itemA.Id, 1), new(itemB.Id, 1)],
                BuyTwoGetOneFreeStrategy.StrategyCode,
                PaymentMethod.BankTransfer,
                "  Adaobi Nwachukwu  "));

        Assert.True(succeeded.IsSuccess);
        SaleDto receipt = succeeded.Value!;
        Assert.Equal("RCP-0001", receipt.ReceiptNumber);
        Assert.Equal("Adaobi Nwachukwu", receipt.CustomerName);
        Assert.Equal(3_890_000L, receipt.SubtotalKobo); // (3 * 480k) + 2,450k
        Assert.Equal(480_000L, receipt.DiscountKobo);   // 1 free Peak Milk
        Assert.Equal(255_750L, receipt.VatKobo);        // 7.5% of 3,410,000
        Assert.Equal(3_665_750L, receipt.TotalKobo);

        IReadOnlyList<ProductDto> productsAfterSuccess = await inventory.GetProductsAsync(includeDiscontinued: false);
        Assert.Equal(7, productsAfterSuccess.Single(p => p.Id == itemA.Id).StockQuantity);
        Assert.Equal(0, productsAfterSuccess.Single(p => p.Id == itemB.Id).StockQuantity);
    }

    [Fact]
    public async Task ReceiptsRemainImmutableAfterProductPriceChange_AndVoidRestoresStockOnce()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAsync();
        await using ShopInventoryDbContext db = harness.CreateDbContext();
        IInventoryService inventory = harness.CreateInventoryService(db);
        ISalesService sales = harness.CreateSalesService(db);

        ProductDto product = (await inventory.CreateProductAsync(
            new("Semovita 5kg", ProductCategory.Groceries, 7500m, 8, 2))).Value!;

        SaleDto receipt = (await sales.CompleteCheckoutAsync(
            new CheckoutRequest(
                [new(product.Id, 2)],
                FixedAmountDiscountStrategy.StrategyCode,
                PaymentMethod.Cash,
                null))).Value!;

        // Price increase & discontinuation must NOT alter historical receipt snapshot
        Assert.True((await inventory.UpdateProductAsync(
            new UpdateProductRequest(product.Id, "Semovita 5kg Gold", ProductCategory.Groceries, 9500m, 6, 2))).IsSuccess);
        Assert.True((await inventory.SetActiveAsync(product.Id, false)).IsSuccess);

        SaleDto reloadedReceipt = Assert.Single(await sales.GetSalesAsync());
        Assert.Equal("Semovita 5kg", reloadedReceipt.Items[0].ProductNameSnapshot);
        Assert.Equal(750_000L, reloadedReceipt.Items[0].UnitPriceKoboSnapshot);
        Assert.Equal(1_500_000L, reloadedReceipt.SubtotalKobo);

        // Voiding restores stock even though product is discontinued, and second void fails cleanly
        ShopResult<SaleDto> voided = await sales.VoidSaleAsync(receipt.Id);
        Assert.True(voided.IsSuccess);
        Assert.Equal(SaleStatus.Voided, voided.Value!.Status);

        IReadOnlyList<ProductDto> allProducts = await inventory.GetProductsAsync(includeDiscontinued: true);
        Assert.Equal(8, Assert.Single(allProducts).StockQuantity);

        ShopResult<SaleDto> doubleVoid = await sales.VoidSaleAsync(receipt.Id);
        Assert.False(doubleVoid.IsSuccess);
        Assert.Equal(ShopErrorKind.AlreadyVoided, doubleVoid.ErrorKind);
    }

    [Fact]
    public async Task CheckoutValidation_RejectsEmptyCartUnknownStrategyAndDiscontinuedProducts()
    {
        await using SqliteTestHarness harness = await SqliteTestHarness.CreateAsync();
        await using ShopInventoryDbContext db = harness.CreateDbContext();
        IInventoryService inventory = harness.CreateInventoryService(db);
        ISalesService sales = harness.CreateSalesService(db);

        ShopResult<SaleDto> empty = await sales.CompleteCheckoutAsync(
            new CheckoutRequest([], NoDiscountStrategy.StrategyCode, PaymentMethod.Cash, null));
        Assert.Equal(ShopErrorKind.EmptyCart, empty.ErrorKind);

        ProductDto product = (await inventory.CreateProductAsync(
            new("Cable", ProductCategory.Electronics, 8500m, 5, 2))).Value!;
        Assert.True((await inventory.SetActiveAsync(product.Id, false)).IsSuccess);

        ShopResult<SaleDto> badStrategy = await sales.CompleteCheckoutAsync(
            new CheckoutRequest([new(product.Id, 1)], "DOES_NOT_EXIST", PaymentMethod.Cash, null));
        Assert.Equal(ShopErrorKind.InvalidStrategy, badStrategy.ErrorKind);

        ShopResult<SaleDto> discontinued = await sales.CompleteCheckoutAsync(
            new CheckoutRequest([new(product.Id, 1)], NoDiscountStrategy.StrategyCode, PaymentMethod.Cash, null));
        Assert.Equal(ShopErrorKind.DiscontinuedProduct, discontinued.ErrorKind);
    }
}
