using CommunityToolkit.Mvvm.ComponentModel;
using ShopInventory.Application.Models;

namespace ShopInventory.Web.ViewModels;

/// <summary>
/// Observable form model backing the Restock modal.
/// </summary>
public partial class RestockFormState : ObservableObject
{
    public Guid ProductId { get; set; }

    public string Sku { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public int CurrentStock { get; set; }

    [ObservableProperty]
    private int _quantityToAdd = 10;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuantityError))]
    private string? _quantityError;

    public bool HasQuantityError => !string.IsNullOrEmpty(QuantityError);

    public void LoadFromProduct(ProductDto product)
    {
        ArgumentNullException.ThrowIfNull(product);

        ProductId = product.Id;
        Sku = product.Sku;
        ProductName = product.Name;
        CurrentStock = product.StockQuantity;
        QuantityToAdd = 10;
        ClearErrors();
    }

    public void ClearErrors()
    {
        QuantityError = null;
    }
}
