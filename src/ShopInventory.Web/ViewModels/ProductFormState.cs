using CommunityToolkit.Mvvm.ComponentModel;
using ShopInventory.Application.Models;
using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Web.ViewModels;

/// <summary>
/// Observable form model backing the Create/Edit Product modal.
/// </summary>
public partial class ProductFormState : ObservableObject
{
    public Guid? ProductId { get; set; }

    public string? Sku { get; set; }

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private ProductCategory _category = ProductCategory.Groceries;

    [ObservableProperty]
    private decimal _unitPriceNaira = 1000m;

    [ObservableProperty]
    private int _stockQuantity = 10;

    [ObservableProperty]
    private int _reorderLevel = 5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNameError))]
    private string? _nameError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPriceError))]
    private string? _priceError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStockError))]
    private string? _stockError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReorderError))]
    private string? _reorderError;

    public bool HasNameError => !string.IsNullOrEmpty(NameError);

    public bool HasPriceError => !string.IsNullOrEmpty(PriceError);

    public bool HasStockError => !string.IsNullOrEmpty(StockError);

    public bool HasReorderError => !string.IsNullOrEmpty(ReorderError);

    public void ResetForCreate()
    {
        ProductId = null;
        Sku = null;
        Name = string.Empty;
        Category = ProductCategory.Groceries;
        UnitPriceNaira = 1000m;
        StockQuantity = 10;
        ReorderLevel = 5;
        ClearErrors();
    }

    public void LoadFromProduct(ProductDto product)
    {
        ArgumentNullException.ThrowIfNull(product);

        ProductId = product.Id;
        Sku = product.Sku;
        Name = product.Name;
        Category = product.Category;
        UnitPriceNaira = MoneyMath.KoboToNaira(product.UnitPriceKobo);
        StockQuantity = product.StockQuantity;
        ReorderLevel = product.ReorderLevel;
        ClearErrors();
    }

    public void ClearErrors()
    {
        NameError = null;
        PriceError = null;
        StockError = null;
        ReorderError = null;
    }

    public void ApplyFieldErrors(IReadOnlyDictionary<string, string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        NameError = errors.TryGetValue(nameof(Product.Name), out string? nameError) ? nameError : null;
        PriceError = errors.TryGetValue(Product.UnitPriceFieldKey, out string? priceError) ? priceError : null;
        StockError = errors.TryGetValue(nameof(Product.StockQuantity), out string? stockError) ? stockError : null;
        ReorderError = errors.TryGetValue(nameof(Product.ReorderLevel), out string? reorderError) ? reorderError : null;
    }
}
