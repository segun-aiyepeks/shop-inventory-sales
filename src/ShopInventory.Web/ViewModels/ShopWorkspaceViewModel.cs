using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing.Strategies;
using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Web.ViewModels;

/// <summary>
/// Strict MVVM workspace ViewModel coordinating POS Checkout, Inventory, and Sales & Receipts.
/// Holds no <c>DbContext</c> or UI component references.
/// </summary>
public partial class ShopWorkspaceViewModel : ObservableObject
{
    private const string UnexpectedErrorMessage =
        "An unexpected error occurred while updating shop data. Please try again.";

    private readonly IInventoryService _inventoryService;
    private readonly ISalesService _salesService;
    private readonly ShopStoreProfile _storeProfile;
    private readonly ILogger<ShopWorkspaceViewModel>? _logger;

    private IReadOnlyList<ProductDto> _products = [];
    private IReadOnlyList<SaleDto> _sales = [];
    private readonly List<CartLineItemViewModel> _cart = [];

    public ShopWorkspaceViewModel(
        IInventoryService inventoryService,
        ISalesService salesService,
        ShopStoreProfile? storeProfile = null,
        ILogger<ShopWorkspaceViewModel>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(inventoryService);
        ArgumentNullException.ThrowIfNull(salesService);

        _inventoryService = inventoryService;
        _salesService = salesService;
        _storeProfile = storeProfile ?? ShopStoreProfile.Default;
        _logger = logger;

        DiscountStrategies = _salesService.GetDiscountStrategies();
        SelectedDiscountCode = DiscountStrategies.FirstOrDefault()?.Code ?? NoDiscountStrategy.StrategyCode;
        CartDiscountSummary = DiscountStrategies.FirstOrDefault()?.Description ?? "Standard retail pricing";
    }

    public string AppBrandName => _storeProfile.AppBrandName;

    public string ShopName => _storeProfile.ShopName;

    public string ShopBranch => _storeProfile.ShopBranch;

    public ProductFormState ProductForm { get; } = new();

    public RestockFormState RestockForm { get; } = new();

    public IReadOnlyList<ProductCategory> AllCategories { get; } =
        Enum.GetValues<ProductCategory>();

    public IReadOnlyList<PaymentMethod> AllPaymentMethods { get; } =
        Enum.GetValues<PaymentMethod>();

    public IReadOnlyList<DiscountStrategyDto> DiscountStrategies { get; }

    [ObservableProperty]
    private ShopWorkspaceTab _activeTab = ShopWorkspaceTab.PosCheckout;

    [ObservableProperty]
    private string _posSearch = string.Empty;

    partial void OnPosSearchChanged(string value) => OnPropertyChanged(nameof(PosCatalog));

    [ObservableProperty]
    private ProductCategory? _selectedPosCategory;

    partial void OnSelectedPosCategoryChanged(ProductCategory? value) => OnPropertyChanged(nameof(PosCatalog));

    [ObservableProperty]
    private string _inventorySearch = string.Empty;

    partial void OnInventorySearchChanged(string value) => OnPropertyChanged(nameof(InventoryItems));

    [ObservableProperty]
    private ProductCategory? _selectedInventoryCategory;

    partial void OnSelectedInventoryCategoryChanged(ProductCategory? value) => OnPropertyChanged(nameof(InventoryItems));

    [ObservableProperty]
    private bool _showDiscontinued;

    partial void OnShowDiscontinuedChanged(bool value) => OnPropertyChanged(nameof(InventoryItems));

    [ObservableProperty]
    private string _customerName = string.Empty;

    [ObservableProperty]
    private PaymentMethod _selectedPaymentMethod = PaymentMethod.CardPos;

    [ObservableProperty]
    private string _selectedDiscountCode = NoDiscountStrategy.StrategyCode;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isProductModalOpen;

    [ObservableProperty]
    private bool _isProductEditMode;

    [ObservableProperty]
    private bool _isRestockModalOpen;

    [ObservableProperty]
    private bool _isReceiptModalOpen;

    [ObservableProperty]
    private bool _isMobileCartOpen;

    [ObservableProperty]
    private SaleDto? _viewingReceipt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFeedback))]
    private string? _feedbackMessage;

    [ObservableProperty]
    private ShopFeedbackSeverity _feedbackSeverity = ShopFeedbackSeverity.Info;

    public bool HasFeedback => !string.IsNullOrEmpty(FeedbackMessage);

    public IReadOnlyList<ProductDto> PosCatalog =>
        _products
            .Where(p => p.IsActive)
            .Where(p => SelectedPosCategory is null || p.Category == SelectedPosCategory)
            .Where(p => MatchesSearch(p, PosSearch))
            .OrderBy(p => p.StockQuantity == 0)
            .ThenBy(p => p.Sku, StringComparer.Ordinal)
            .ToArray();

    public IReadOnlyList<ProductDto> InventoryItems =>
        _products
            .Where(p => ShowDiscontinued || p.IsActive)
            .Where(p => SelectedInventoryCategory is null || p.Category == SelectedInventoryCategory)
            .Where(p => MatchesSearch(p, InventorySearch))
            .OrderByDescending(p => p.IsActive)
            .ThenBy(p => p.Sku, StringComparer.Ordinal)
            .ToArray();

    public IReadOnlyList<CartLineItemViewModel> CartItems => _cart.ToArray();

    public IReadOnlyList<SaleDto> Sales => _sales;

    public int CartItemCount => _cart.Sum(i => i.Quantity);

    public int LowStockCount => _products.Count(p => p.IsActive && p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel);

    public int OutOfStockCount => _products.Count(p => p.IsActive && p.StockQuantity == 0);

    public int CompletedSalesCount => _sales.Count(s => s.Status == SaleStatus.Completed);

    public long TotalRevenueKobo => _sales.Where(s => s.Status == SaleStatus.Completed).Sum(s => s.TotalKobo);

    public long CartSubtotalKobo { get; private set; }

    public long CartDiscountKobo { get; private set; }

    public string CartDiscountSummary { get; private set; } = string.Empty;

    public long CartNetAfterDiscountKobo { get; private set; }

    public long CartVatKobo { get; private set; }

    public long CartTotalKobo { get; private set; }

    public static string FormatNaira(long kobo) => MoneyMath.FormatNaira(kobo);

    public static string GetCategoryDisplayName(ProductCategory category) => category.ToDisplayName();

    public static string GetPaymentDisplayName(PaymentMethod method) => method.ToDisplayName();

    public void SelectTab(ShopWorkspaceTab tab)
    {
        ActiveTab = tab;
        IsMobileCartOpen = false;
    }

    [RelayCommand]
    private void OpenMobileCart() => IsMobileCartOpen = true;

    [RelayCommand]
    private void CloseMobileCart() => IsMobileCartOpen = false;

    public void SelectPosCategory(ProductCategory? category) => SelectedPosCategory = category;

    public void SelectInventoryCategory(ProductCategory? category) => SelectedInventoryCategory = category;

    public int GetCartQuantity(Guid productId) =>
        _cart.FirstOrDefault(i => i.ProductId == productId)?.Quantity ?? 0;

    [RelayCommand]
    private void DismissFeedback() => FeedbackMessage = null;

    [RelayCommand]
    public void OpenCreateProductModal()
    {
        ProductForm.ResetForCreate();
        IsProductEditMode = false;
        IsProductModalOpen = true;
    }

    public void OpenEditProductModal(Guid productId)
    {
        ProductDto? product = _products.FirstOrDefault(p => p.Id == productId);
        if (product is null)
        {
            SetFeedback("Product was not found.", ShopFeedbackSeverity.Error);
            return;
        }

        ProductForm.LoadFromProduct(product);
        IsProductEditMode = true;
        IsProductModalOpen = true;
    }

    [RelayCommand]
    private void CloseProductModal() => IsProductModalOpen = false;

    public void OpenRestockModal(Guid productId)
    {
        ProductDto? product = _products.FirstOrDefault(p => p.Id == productId);
        if (product is null)
        {
            SetFeedback("Product was not found.", ShopFeedbackSeverity.Error);
            return;
        }

        RestockForm.LoadFromProduct(product);
        IsRestockModalOpen = true;
    }

    [RelayCommand]
    private void CloseRestockModal() => IsRestockModalOpen = false;

    public void OpenReceiptModal(Guid saleId)
    {
        SaleDto? sale = _sales.FirstOrDefault(s => s.Id == saleId);
        if (sale is null)
        {
            SetFeedback("Receipt was not found.", ShopFeedbackSeverity.Error);
            return;
        }

        ViewingReceipt = sale;
        IsReceiptModalOpen = true;
    }

    [RelayCommand]
    private void CloseReceiptModal() => IsReceiptModalOpen = false;

    [RelayCommand]
    public async Task LoadWorkspaceAsync(CancellationToken ct = default)
    {
        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        try
        {
            await ReloadAllDataAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Unexpected failure while loading shop workspace.");
            SetFeedback(UnexpectedErrorMessage, ShopFeedbackSeverity.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public Task SetDiscountStrategyAsync(string strategyCode, CancellationToken ct = default)
    {
        SelectedDiscountCode = strategyCode;
        return RunBusyActionAsync(RefreshCartPreviewAsync, ct);
    }

    public Task AddToCartAsync(Guid productId, CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            ProductDto? product = _products.FirstOrDefault(p => p.Id == productId);
            if (product is null)
            {
                SetFeedback("Product was not found.", ShopFeedbackSeverity.Error);
                return;
            }

            if (!product.IsActive)
            {
                SetFeedback($"{product.Name} is discontinued and cannot be sold.", ShopFeedbackSeverity.Warning);
                return;
            }

            int idx = _cart.FindIndex(i => i.ProductId == productId);
            int requestedQty = idx >= 0 ? _cart[idx].Quantity + 1 : 1;

            if (requestedQty > product.StockQuantity)
            {
                SetFeedback(
                    $"Only {product.StockQuantity} unit(s) of {product.Name} left in stock.",
                    ShopFeedbackSeverity.Warning);
                return;
            }

            if (idx >= 0)
            {
                _cart[idx] = _cart[idx] with
                {
                    Sku = product.Sku,
                    Name = product.Name,
                    UnitPriceKobo = product.UnitPriceKobo,
                    Quantity = requestedQty
                };
            }
            else
            {
                _cart.Add(new CartLineItemViewModel(
                    product.Id,
                    product.Sku,
                    product.Name,
                    product.UnitPriceKobo,
                    1));
            }

            await RefreshCartPreviewAsync(token);
        }, ct);

    public Task DecrementCartItemAsync(Guid productId, CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            int idx = _cart.FindIndex(i => i.ProductId == productId);
            if (idx < 0)
            {
                return;
            }

            if (_cart[idx].Quantity <= 1)
            {
                _cart.RemoveAt(idx);
            }
            else
            {
                _cart[idx] = _cart[idx] with { Quantity = _cart[idx].Quantity - 1 };
            }

            await RefreshCartPreviewAsync(token);
        }, ct);

    public Task RemoveCartItemAsync(Guid productId, CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            if (_cart.RemoveAll(i => i.ProductId == productId) > 0)
            {
                await RefreshCartPreviewAsync(token);
            }
        }, ct);

    [RelayCommand]
    public Task ClearCartAsync(CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            _cart.Clear();
            CustomerName = string.Empty;
            SelectedDiscountCode = DiscountStrategies.FirstOrDefault()?.Code ?? NoDiscountStrategy.StrategyCode;
            await RefreshCartPreviewAsync(token);
        }, ct);

    [RelayCommand]
    public Task CompleteSaleAsync(CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            CheckoutLineRequest[] lines = _cart
                .Select(i => new CheckoutLineRequest(i.ProductId, i.Quantity))
                .ToArray();

            var request = new CheckoutRequest(
                lines,
                SelectedDiscountCode,
                SelectedPaymentMethod,
                CustomerName);

            ShopResult<SaleDto> result = await _salesService.CompleteCheckoutAsync(request, token);
            if (!result.IsSuccess)
            {
                await ReloadAllDataAsync(token);
                ApplyFailureFeedback(result);
                return;
            }

            SaleDto sale = result.Value!;
            _cart.Clear();
            CustomerName = string.Empty;
            IsMobileCartOpen = false;
            ViewingReceipt = sale;
            IsReceiptModalOpen = true;

            await ReloadAllDataAsync(token);
            SetFeedback(
                $"Sale {sale.ReceiptNumber} completed ({FormatNaira(sale.TotalKobo)}).",
                ShopFeedbackSeverity.Info);
        }, ct);

    [RelayCommand]
    public Task SaveProductFormAsync(CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            ProductForm.ClearErrors();

            if (IsProductEditMode && ProductForm.ProductId is null)
            {
                IsProductModalOpen = false;
                SetFeedback("Product was not found.", ShopFeedbackSeverity.Error);
                return;
            }

            ShopResult<ProductDto> result = !IsProductEditMode
                ? await _inventoryService.CreateProductAsync(
                    new CreateProductRequest(
                        ProductForm.Name,
                        ProductForm.Category,
                        ProductForm.UnitPriceNaira,
                        ProductForm.StockQuantity,
                        ProductForm.ReorderLevel),
                    token)
                : await _inventoryService.UpdateProductAsync(
                    new UpdateProductRequest(
                        ProductForm.ProductId!.Value,
                        ProductForm.Name,
                        ProductForm.Category,
                        ProductForm.UnitPriceNaira,
                        ProductForm.StockQuantity,
                        ProductForm.ReorderLevel),
                    token);

            if (!result.IsSuccess)
            {
                if (result.ErrorKind == ShopErrorKind.Validation)
                {
                    ProductForm.ApplyFieldErrors(result.FieldErrors);
                    return;
                }

                IsProductModalOpen = false;
                await ReloadAllDataAsync(token);
                ApplyFailureFeedback(result);
                return;
            }

            ProductDto saved = result.Value!;
            IsProductModalOpen = false;
            await ReloadAllDataAsync(token);

            SetFeedback(
                !IsProductEditMode
                    ? $"Added {saved.Sku} ({saved.Name}) to inventory."
                    : $"Updated {saved.Sku}.",
                ShopFeedbackSeverity.Info);
        }, ct);

    [RelayCommand]
    public Task ConfirmRestockAsync(CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            RestockForm.ClearErrors();

            ShopResult<ProductDto> result =
                await _inventoryService.RestockAsync(RestockForm.ProductId, RestockForm.QuantityToAdd, token);

            if (!result.IsSuccess)
            {
                if (result.ErrorKind == ShopErrorKind.Validation)
                {
                    RestockForm.QuantityError = result.ErrorMessage ?? "Restock quantity must be at least 1";
                    return;
                }

                IsRestockModalOpen = false;
                await ReloadAllDataAsync(token);
                ApplyFailureFeedback(result);
                return;
            }

            ProductDto updated = result.Value!;
            IsRestockModalOpen = false;
            await ReloadAllDataAsync(token);
            SetFeedback(
                $"Restocked {updated.Sku} by +{RestockForm.QuantityToAdd} (now {updated.StockQuantity} in stock).",
                ShopFeedbackSeverity.Info);
        }, ct);

    public Task ToggleProductActiveAsync(Guid productId, CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            ProductDto? current = _products.FirstOrDefault(p => p.Id == productId);
            if (current is null)
            {
                SetFeedback("Product was not found.", ShopFeedbackSeverity.Error);
                return;
            }

            ShopResult<ProductDto> result = await _inventoryService.SetActiveAsync(productId, !current.IsActive, token);
            if (!result.IsSuccess)
            {
                await ReloadAllDataAsync(token);
                ApplyFailureFeedback(result);
                return;
            }

            ProductDto updated = result.Value!;
            if (!updated.IsActive)
            {
                _cart.RemoveAll(c => c.ProductId == updated.Id);
            }

            await ReloadAllDataAsync(token);
            SetFeedback(
                updated.IsActive
                    ? $"Reactivated {updated.Sku} ({updated.Name})."
                    : $"Discontinued {updated.Sku} ({updated.Name}).",
                ShopFeedbackSeverity.Info);
        }, ct);

    public Task VoidSaleAsync(Guid saleId, CancellationToken ct = default) =>
        RunBusyActionAsync(async token =>
        {
            ShopResult<SaleDto> result = await _salesService.VoidSaleAsync(saleId, token);
            await ReloadAllDataAsync(token);

            if (!result.IsSuccess)
            {
                ApplyFailureFeedback(result);
                return;
            }

            SaleDto voided = result.Value!;
            if (ViewingReceipt?.Id == voided.Id)
            {
                ViewingReceipt = voided;
            }

            SetFeedback(
                $"Voided {voided.ReceiptNumber} and restored stock quantities.",
                ShopFeedbackSeverity.Info);
        }, ct);

    private async Task RunBusyActionAsync(Func<CancellationToken, Task> action, CancellationToken ct)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await action(ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Unexpected failure while performing shop operation.");
            SetFeedback(UnexpectedErrorMessage, ShopFeedbackSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ReloadAllDataAsync(CancellationToken ct)
    {
        _products = await _inventoryService.GetProductsAsync(includeDiscontinued: true, ct);
        _sales = await _salesService.GetSalesAsync(ct);

        SyncCartWithCatalog();
        await RefreshCartPreviewAsync(ct);
        NotifyWorkspaceChanged();
    }

    private void SyncCartWithCatalog()
    {
        if (_cart.Count == 0)
        {
            return;
        }

        Dictionary<Guid, ProductDto> byId = _products.ToDictionary(p => p.Id);
        for (int i = _cart.Count - 1; i >= 0; i--)
        {
            CartLineItemViewModel line = _cart[i];
            if (!byId.TryGetValue(line.ProductId, out ProductDto? product) || !product.IsActive)
            {
                _cart.RemoveAt(i);
                continue;
            }

            _cart[i] = line with
            {
                Sku = product.Sku,
                Name = product.Name,
                UnitPriceKobo = product.UnitPriceKobo
            };
        }
    }

    private async Task RefreshCartPreviewAsync(CancellationToken ct)
    {
        CheckoutLineRequest[] lines = _cart
            .Select(i => new CheckoutLineRequest(i.ProductId, i.Quantity))
            .ToArray();

        ShopResult<CartPricingPreviewDto> previewResult =
            await _salesService.PreviewCheckoutAsync(lines, SelectedDiscountCode, ct);

        if (previewResult.IsSuccess && previewResult.Value is { } preview)
        {
            CartSubtotalKobo = preview.SubtotalKobo;
            CartDiscountKobo = preview.DiscountKobo;
            CartDiscountSummary = preview.DiscountSummary;
            CartNetAfterDiscountKobo = preview.NetAfterDiscountKobo;
            CartVatKobo = preview.VatKobo;
            CartTotalKobo = preview.TotalKobo;
        }
        else
        {
            CartSubtotalKobo = 0L;
            CartDiscountKobo = 0L;
            CartDiscountSummary = previewResult.ErrorMessage ?? "Select a discount strategy";
            CartNetAfterDiscountKobo = 0L;
            CartVatKobo = 0L;
            CartTotalKobo = 0L;
        }

        NotifyCartTotalsChanged();
    }

    private static bool MatchesSearch(ProductDto product, string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }

        string trimmed = search.Trim();
        return product.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
               product.Sku.Contains(trimmed, StringComparison.OrdinalIgnoreCase);
    }

    private void ApplyFailureFeedback<T>(ShopResult<T> result)
    {
        string message = result.ErrorMessage ?? "Action rejected.";
        ShopFeedbackSeverity severity = result.ErrorKind switch
        {
            ShopErrorKind.InsufficientStock or
            ShopErrorKind.EmptyCart or
            ShopErrorKind.AlreadyVoided or
            ShopErrorKind.DiscontinuedProduct => ShopFeedbackSeverity.Warning,
            _ => ShopFeedbackSeverity.Error
        };

        SetFeedback(message, severity);
    }

    private void SetFeedback(string message, ShopFeedbackSeverity severity)
    {
        FeedbackSeverity = severity;
        FeedbackMessage = message;
    }

    public string MobileBasketSummary
    {
        get
        {
            if (_cart.Count == 0)
            {
                return "Tap + Add to pick products";
            }

            if (_cart.Count == 1)
            {
                return _cart[0].Name;
            }

            if (_cart.Count == 2)
            {
                return $"{_cart[0].Name}, {_cart[1].Name}";
            }

            return $"{_cart[0].Name}, {_cart[1].Name} (+{_cart.Count - 2} more)";
        }
    }

    private void NotifyCartTotalsChanged()
    {
        OnPropertyChanged(nameof(CartItems));
        OnPropertyChanged(nameof(CartItemCount));
        OnPropertyChanged(nameof(CartSubtotalKobo));
        OnPropertyChanged(nameof(CartDiscountKobo));
        OnPropertyChanged(nameof(CartDiscountSummary));
        OnPropertyChanged(nameof(CartNetAfterDiscountKobo));
        OnPropertyChanged(nameof(CartVatKobo));
        OnPropertyChanged(nameof(CartTotalKobo));
        OnPropertyChanged(nameof(MobileBasketSummary));
    }

    private void NotifyWorkspaceChanged()
    {
        OnPropertyChanged(nameof(PosCatalog));
        OnPropertyChanged(nameof(InventoryItems));
        OnPropertyChanged(nameof(Sales));
        OnPropertyChanged(nameof(LowStockCount));
        OnPropertyChanged(nameof(OutOfStockCount));
        OnPropertyChanged(nameof(CompletedSalesCount));
        OnPropertyChanged(nameof(TotalRevenueKobo));
        NotifyCartTotalsChanged();
    }
}
