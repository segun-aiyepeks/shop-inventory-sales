namespace ShopInventory.Domain.Enums;

/// <summary>
/// Product department categories for the retail catalog.
/// </summary>
public enum ProductCategory
{
    Beverages = 0,
    Groceries = 1,
    Electronics = 2,
    PersonalCare = 3,
    Household = 4,
    Stationery = 5
}

/// <summary>
/// Presentation-neutral display names for <see cref="ProductCategory"/>.
/// </summary>
public static class ProductCategoryExtensions
{
    public static string ToDisplayName(this ProductCategory category) => category switch
    {
        ProductCategory.Beverages => "Beverages",
        ProductCategory.Groceries => "Groceries",
        ProductCategory.Electronics => "Electronics",
        ProductCategory.PersonalCare => "Personal Care",
        ProductCategory.Household => "Household",
        ProductCategory.Stationery => "Stationery",
        _ => category.ToString()
    };
}
