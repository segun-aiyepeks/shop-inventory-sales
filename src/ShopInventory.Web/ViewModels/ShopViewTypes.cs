namespace ShopInventory.Web.ViewModels;

/// <summary>
/// Severity levels mapped to the shop feedback alert banner.
/// </summary>
public enum ShopFeedbackSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2
}

/// <summary>
/// Top-level workspace navigation tabs.
/// </summary>
public enum ShopWorkspaceTab
{
    PosCheckout = 0,
    Inventory = 1,
    Receipts = 2
}

/// <summary>
/// Observable UI line model representing a product currently in the POS checkout basket.
/// </summary>
public sealed record CartLineItemViewModel(
    Guid ProductId,
    string Sku,
    string Name,
    long UnitPriceKobo,
    int Quantity)
{
    public long LineTotalKobo => UnitPriceKobo * Quantity;
}
