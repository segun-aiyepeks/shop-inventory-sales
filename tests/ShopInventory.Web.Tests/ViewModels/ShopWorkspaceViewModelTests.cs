using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Application.Services;
using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Pricing.Strategies;
using ShopInventory.Web.ViewModels;

namespace ShopInventory.Web.Tests.ViewModels;

public sealed class ShopWorkspaceViewModelTests
{
    [Fact]
    public async Task LoadWorkspaceAsync_PopulatesCatalogAlertsReceiptsAndStoreBranding()
    {
        var fake = new FakeShopServices();
        fake.Seed();
        var vm = new ShopWorkspaceViewModel(fake, fake);

        await vm.LoadWorkspaceAsync();

        Assert.Equal("KoboTill", vm.AppBrandName);
        Assert.Equal("EkoFresh Supermarket", vm.ShopName);
        Assert.Equal(2, vm.PosCatalog.Count); // Discontinued item hidden from POS
        Assert.Equal(1, vm.LowStockCount);
        Assert.Equal(0, vm.OutOfStockCount);
        Assert.Equal(1, vm.CompletedSalesCount);
        Assert.Equal(1_075_000L, vm.TotalRevenueKobo);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task AddToCartAndStrategyChange_RepriceLiveWithVat()
    {
        var fake = new FakeShopServices();
        fake.Seed();
        var vm = new ShopWorkspaceViewModel(fake, fake);
        await vm.LoadWorkspaceAsync();

        Guid milkId = vm.PosCatalog[0].Id; // SKU-0001 @ 480,000 kobo (₦4,800)
        await vm.AddToCartAsync(milkId);
        await vm.AddToCartAsync(milkId);

        Assert.Equal(2, vm.CartItemCount);
        Assert.Equal(960_000L, vm.CartSubtotalKobo);
        Assert.Equal(72_000L, vm.CartVatKobo);
        Assert.Equal(1_032_000L, vm.CartTotalKobo);

        await vm.SetDiscountStrategyAsync(PercentageDiscountStrategy.StrategyCode);
        Assert.Equal(96_000L, vm.CartDiscountKobo);
        Assert.Equal(64_800L, vm.CartVatKobo);
        Assert.Equal(928_800L, vm.CartTotalKobo);
    }

    [Fact]
    public async Task LiveRepricing_EditingProductPriceUpdatesActiveCartLineAndTotals()
    {
        var fake = new FakeShopServices();
        fake.Seed();
        var vm = new ShopWorkspaceViewModel(fake, fake);
        await vm.LoadWorkspaceAsync();

        ProductDto milk = vm.PosCatalog[0];
        await vm.AddToCartAsync(milk.Id);
        Assert.Equal(480_000L, Assert.Single(vm.CartItems).UnitPriceKobo);

        vm.OpenEditProductModal(milk.Id);
        vm.ProductForm.UnitPriceNaira = 6000m; // Raised from ₦4,800 to ₦6,000
        await vm.SaveProductFormCommand.ExecuteAsync(null);

        Assert.False(vm.IsProductModalOpen);
        CartLineItemViewModel updatedLine = Assert.Single(vm.CartItems);
        Assert.Equal(600_000L, updatedLine.UnitPriceKobo);
        Assert.Equal(600_000L, vm.CartSubtotalKobo);
        Assert.Equal(45_000L, vm.CartVatKobo);
        Assert.Equal(645_000L, vm.CartTotalKobo);
    }

    [Fact]
    public async Task SaveProductFormAsync_KeepsModalOpenOnValidationFailure_AndClosesOnSuccess()
    {
        var fake = new FakeShopServices();
        fake.Seed();
        var vm = new ShopWorkspaceViewModel(fake, fake);
        await vm.LoadWorkspaceAsync();

        vm.OpenCreateProductModal();
        vm.ProductForm.Name = "   ";
        vm.ProductForm.UnitPriceNaira = 10.123m;

        await vm.SaveProductFormCommand.ExecuteAsync(null);

        Assert.True(vm.IsProductModalOpen);
        Assert.True(vm.ProductForm.HasNameError);
        Assert.True(vm.ProductForm.HasPriceError);

        vm.ProductForm.Name = "Indomie Carton";
        vm.ProductForm.UnitPriceNaira = 12800m;
        await vm.SaveProductFormCommand.ExecuteAsync(null);

        Assert.False(vm.IsProductModalOpen);
        Assert.False(vm.ProductForm.HasNameError);
        Assert.Equal(3, vm.PosCatalog.Count);
        Assert.Equal(ShopFeedbackSeverity.Info, vm.FeedbackSeverity);
    }

    [Fact]
    public async Task CompleteSaleRestockDiscontinueAndVoid_UpdateWorkspaceCleanly()
    {
        var fake = new FakeShopServices();
        fake.Seed();
        var vm = new ShopWorkspaceViewModel(fake, fake);
        await vm.LoadWorkspaceAsync();

        ProductDto milk = vm.PosCatalog[0];
        await vm.AddToCartAsync(milk.Id);
        vm.CustomerName = "Kemi Balogun";

        await vm.CompleteSaleCommand.ExecuteAsync(null);
        Assert.True(vm.IsReceiptModalOpen);
        Assert.NotNull(vm.ViewingReceipt);
        Assert.Empty(vm.CartItems);
        Assert.Equal(2, vm.CompletedSalesCount);

        Guid newSaleId = vm.ViewingReceipt!.Id;
        await vm.VoidSaleAsync(newSaleId);
        Assert.Equal(SaleStatus.Voided, vm.ViewingReceipt.Status);
        Assert.Equal(1, vm.CompletedSalesCount);

        // Restock SKU-0001
        vm.OpenRestockModal(milk.Id);
        vm.RestockForm.QuantityToAdd = 5;
        await vm.ConfirmRestockCommand.ExecuteAsync(null);
        Assert.False(vm.IsRestockModalOpen);

        // Discontinuing a product removes it from active cart & catalog
        await vm.AddToCartAsync(milk.Id);
        Assert.Single(vm.CartItems);
        await vm.ToggleProductActiveAsync(milk.Id);
        Assert.Empty(vm.CartItems);
    }

    [Fact]
    public async Task UnexpectedException_SetsSafeUserErrorAndResetsLoadingFlags()
    {
        var fake = new FakeShopServices
        {
            ThrowOnNextCall = new InvalidOperationException("Database connection string leak test")
        };
        var vm = new ShopWorkspaceViewModel(fake, fake);

        await vm.LoadWorkspaceAsync();

        Assert.False(vm.IsLoading);
        Assert.False(vm.IsBusy);
        Assert.Equal(ShopFeedbackSeverity.Error, vm.FeedbackSeverity);
        Assert.DoesNotContain("connection string", vm.FeedbackMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("unexpected error", vm.FeedbackMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MobileCartSheet_TracksBasketSummaryAndClosesOnCheckoutOrTabChange()
    {
        var fake = new FakeShopServices();
        fake.Seed();
        var vm = new ShopWorkspaceViewModel(fake, fake);
        await vm.LoadWorkspaceAsync();

        Assert.False(vm.IsMobileCartOpen);
        Assert.Equal("Tap + Add to pick products", vm.MobileBasketSummary);

        await vm.AddToCartAsync(vm.PosCatalog[0].Id);
        Assert.Equal("Peak Milk", vm.MobileBasketSummary);

        await vm.AddToCartAsync(vm.PosCatalog[1].Id);
        Assert.Equal("Peak Milk, Lotion", vm.MobileBasketSummary);

        vm.OpenMobileCartCommand.Execute(null);
        Assert.True(vm.IsMobileCartOpen);

        vm.SelectTab(ShopWorkspaceTab.Inventory);
        Assert.False(vm.IsMobileCartOpen);

        vm.SelectTab(ShopWorkspaceTab.PosCheckout);
        vm.OpenMobileCartCommand.Execute(null);
        Assert.True(vm.IsMobileCartOpen);

        await vm.CompleteSaleCommand.ExecuteAsync(null);
        Assert.False(vm.IsMobileCartOpen);
        Assert.True(vm.IsReceiptModalOpen);
        Assert.Equal("Tap + Add to pick products", vm.MobileBasketSummary);
    }

    private sealed class FakeShopServices : IInventoryService, ISalesService
    {
        private readonly List<ProductDto> _products = [];
        private readonly List<SaleDto> _sales = [];
        private readonly DiscountStrategyResolver _resolver = new(
        [
            new NoDiscountStrategy(),
            new PercentageDiscountStrategy(),
            new FixedAmountDiscountStrategy(),
            new BulkThresholdDiscountStrategy(),
            new BuyTwoGetOneFreeStrategy()
        ]);

        private int _nextSku = 1;
        private int _nextReceipt = 1;

        public Exception? ThrowOnNextCall { get; set; }

        public void Seed()
        {
            DateTime now = new(2026, 2, 10, 10, 0, 0, DateTimeKind.Utc);
            var p1 = new ProductDto(Guid.NewGuid(), "SKU-0001", "Peak Milk", ProductCategory.Beverages, 480_000L, 10, 3, true, now, now);
            var p2 = new ProductDto(Guid.NewGuid(), "SKU-0002", "Lotion", ProductCategory.PersonalCare, 490_000L, 2, 4, true, now, now);
            var p3 = new ProductDto(Guid.NewGuid(), "SKU-0003", "Old Item", ProductCategory.Household, 100_000L, 5, 1, false, now, now);
            _products.AddRange([p1, p2, p3]);
            _nextSku = 4;

            var s1 = new SaleDto(
                Guid.NewGuid(),
                "RCP-0001",
                "Walk-in",
                PaymentMethod.Cash,
                NoDiscountStrategy.StrategyCode,
                "No Discount",
                "Standard retail pricing",
                1_000_000L,
                0L,
                75_000L,
                1_075_000L,
                SaleStatus.Completed,
                now,
                null,
                [new SaleLineItemDto(Guid.NewGuid(), p1.Id, p1.Sku, p1.Name, 500_000L, 2, 1_000_000L)]);
            _sales.Add(s1);
            _nextReceipt = 2;
        }

        public Task<IReadOnlyList<ProductDto>> GetProductsAsync(bool includeDiscontinued, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            IReadOnlyList<ProductDto> result = _products
                .Where(p => includeDiscontinued || p.IsActive)
                .OrderBy(p => p.Sku, StringComparer.Ordinal)
                .ToArray();
            return Task.FromResult(result);
        }

        public Task<ShopResult<ProductDto>> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            (string name, long kobo, IReadOnlyDictionary<string, string> errors) =
                Product.ValidateFields(request.Name, request.UnitPriceNaira, request.StockQuantity, request.ReorderLevel);
            if (errors.Count > 0)
            {
                return Task.FromResult(ShopResult<ProductDto>.ValidationFailure(errors));
            }

            DateTime now = DateTime.UtcNow;
            var created = new ProductDto(Guid.NewGuid(), $"SKU-{_nextSku++:D4}", name, request.Category, kobo, request.StockQuantity, request.ReorderLevel, true, now, now);
            _products.Add(created);
            return Task.FromResult(ShopResult<ProductDto>.Success(created));
        }

        public Task<ShopResult<ProductDto>> UpdateProductAsync(UpdateProductRequest request, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            (string name, long kobo, IReadOnlyDictionary<string, string> errors) =
                Product.ValidateFields(request.Name, request.UnitPriceNaira, request.StockQuantity, request.ReorderLevel);
            if (errors.Count > 0)
            {
                return Task.FromResult(ShopResult<ProductDto>.ValidationFailure(errors));
            }

            int idx = _products.FindIndex(p => p.Id == request.ProductId);
            if (idx < 0)
            {
                return Task.FromResult(ShopResult<ProductDto>.NotFound("Product was not found."));
            }

            ProductDto updated = _products[idx] with
            {
                Name = name,
                Category = request.Category,
                UnitPriceKobo = kobo,
                StockQuantity = request.StockQuantity,
                ReorderLevel = request.ReorderLevel
            };
            _products[idx] = updated;
            return Task.FromResult(ShopResult<ProductDto>.Success(updated));
        }

        public Task<ShopResult<ProductDto>> RestockAsync(Guid productId, int quantityToAdd, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            if (quantityToAdd < 1)
            {
                return Task.FromResult(ShopResult<ProductDto>.ValidationFailure("QuantityToAdd", "Restock quantity must be at least 1"));
            }

            int idx = _products.FindIndex(p => p.Id == productId);
            if (idx < 0)
            {
                return Task.FromResult(ShopResult<ProductDto>.NotFound("Product was not found."));
            }

            ProductDto updated = _products[idx] with { StockQuantity = _products[idx].StockQuantity + quantityToAdd };
            _products[idx] = updated;
            return Task.FromResult(ShopResult<ProductDto>.Success(updated));
        }

        public Task<ShopResult<ProductDto>> SetActiveAsync(Guid productId, bool isActive, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            int idx = _products.FindIndex(p => p.Id == productId);
            if (idx < 0)
            {
                return Task.FromResult(ShopResult<ProductDto>.NotFound("Product was not found."));
            }

            ProductDto updated = _products[idx] with { IsActive = isActive };
            _products[idx] = updated;
            return Task.FromResult(ShopResult<ProductDto>.Success(updated));
        }

        public IReadOnlyList<DiscountStrategyDto> GetDiscountStrategies() =>
            _resolver.GetAvailableStrategies();

        public Task<ShopResult<CartPricingPreviewDto>> PreviewCheckoutAsync(
            IReadOnlyList<CheckoutLineRequest> lines,
            string? discountStrategyCode,
            CancellationToken ct = default)
        {
            ThrowIfConfigured();
            IDiscountStrategy strategy = _resolver.Resolve(discountStrategyCode) ?? new NoDiscountStrategy();
            DiscountLineItem[] pricingItems = lines
                .Select(l =>
                {
                    ProductDto p = _products.First(x => x.Id == l.ProductId);
                    return new DiscountLineItem(p.Id, p.Sku, p.Name, p.UnitPriceKobo, l.Quantity);
                })
                .ToArray();

            return Task.FromResult(ShopResult<CartPricingPreviewDto>.Success(CheckoutPricer.Price(pricingItems, strategy).ToPreviewDto()));
        }

        public Task<ShopResult<SaleDto>> CompleteCheckoutAsync(CheckoutRequest request, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            IDiscountStrategy strategy = _resolver.Resolve(request.DiscountStrategyCode) ?? new NoDiscountStrategy();
            List<DiscountLineItem> pricingItems = [];
            List<SaleLineItemDto> saleItems = [];

            foreach (CheckoutLineRequest line in request.Lines)
            {
                int idx = _products.FindIndex(p => p.Id == line.ProductId);
                ProductDto p = _products[idx];
                if (line.Quantity > p.StockQuantity)
                {
                    return Task.FromResult(ShopResult<SaleDto>.InsufficientStock($"Only {p.StockQuantity} unit(s) of {p.Name} left in stock."));
                }

                _products[idx] = p with { StockQuantity = p.StockQuantity - line.Quantity };
                pricingItems.Add(new(p.Id, p.Sku, p.Name, p.UnitPriceKobo, line.Quantity));
                saleItems.Add(new(Guid.NewGuid(), p.Id, p.Sku, p.Name, p.UnitPriceKobo, line.Quantity, p.UnitPriceKobo * line.Quantity));
            }

            PricingBreakdown breakdown = CheckoutPricer.Price(pricingItems, strategy);
            var sale = new SaleDto(
                Guid.NewGuid(),
                $"RCP-{_nextReceipt++:D4}",
                string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim(),
                request.PaymentMethod,
                breakdown.StrategyCode,
                breakdown.StrategyName,
                breakdown.DiscountSummary,
                breakdown.SubtotalKobo,
                breakdown.DiscountKobo,
                breakdown.VatKobo,
                breakdown.TotalKobo,
                SaleStatus.Completed,
                DateTime.UtcNow,
                null,
                saleItems);

            _sales.Insert(0, sale);
            return Task.FromResult(ShopResult<SaleDto>.Success(sale));
        }

        public Task<IReadOnlyList<SaleDto>> GetSalesAsync(CancellationToken ct = default)
        {
            ThrowIfConfigured();
            return Task.FromResult<IReadOnlyList<SaleDto>>(_sales.ToArray());
        }

        public Task<ShopResult<SaleDto>> VoidSaleAsync(Guid saleId, CancellationToken ct = default)
        {
            ThrowIfConfigured();
            int idx = _sales.FindIndex(s => s.Id == saleId);
            if (idx < 0)
            {
                return Task.FromResult(ShopResult<SaleDto>.NotFound("Receipt was not found."));
            }

            SaleDto voided = _sales[idx] with { Status = SaleStatus.Voided, VoidedAtUtc = DateTime.UtcNow };
            _sales[idx] = voided;
            return Task.FromResult(ShopResult<SaleDto>.Success(voided));
        }

        private void ThrowIfConfigured()
        {
            if (ThrowOnNextCall is null)
            {
                return;
            }

            Exception ex = ThrowOnNextCall;
            ThrowOnNextCall = null;
            throw ex;
        }
    }
}
