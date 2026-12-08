using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Rules;
using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Domain.Entities;

/// <summary>
/// Retail inventory product aggregate enforcing pricing precision, non-negative stock, and soft-discontinuation.
/// </summary>
public sealed class Product
{
    public const int MaxNameLength = 120;
    public const string UnitPriceFieldKey = "UnitPriceNaira";

    private Product()
    {
        Sku = string.Empty;
        Name = string.Empty;
    }

    private Product(
        Guid id,
        string sku,
        string name,
        ProductCategory category,
        long unitPriceKobo,
        int stockQuantity,
        int reorderLevel,
        bool isActive,
        DateTime createdAtUtc,
        DateTime updatedAtUtc)
    {
        Id = id;
        Sku = sku;
        Name = name;
        Category = category;
        UnitPriceKobo = unitPriceKobo;
        StockQuantity = stockQuantity;
        ReorderLevel = reorderLevel;
        IsActive = isActive;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    public Guid Id { get; private set; }

    public string Sku { get; private set; }

    public string Name { get; private set; }

    public ProductCategory Category { get; private set; }

    public long UnitPriceKobo { get; private set; }

    public int StockQuantity { get; private set; }

    public int ReorderLevel { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public static (string TrimmedName, long UnitPriceKobo, IReadOnlyDictionary<string, string> Errors) ValidateFields(
        string? name,
        decimal unitPriceNaira,
        int stockQuantity,
        int reorderLevel)
    {
        string trimmedName = (name ?? string.Empty).Trim();
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            errors[nameof(Name)] = "Product name is required";
        }
        else if (trimmedName.Length > MaxNameLength)
        {
            errors[nameof(Name)] = $"Product name cannot exceed {MaxNameLength} characters";
        }

        if (!MoneyMath.TryNairaToKobo(unitPriceNaira, out long unitPriceKobo, out string? priceError))
        {
            errors[UnitPriceFieldKey] = priceError!;
        }

        if (stockQuantity < 0)
        {
            errors[nameof(StockQuantity)] = "Stock quantity cannot be negative";
        }

        if (reorderLevel < 0)
        {
            errors[nameof(ReorderLevel)] = "Reorder level cannot be negative";
        }

        return (trimmedName, unitPriceKobo, errors);
    }

    public static Product Create(
        string sku,
        string name,
        ProductCategory category,
        long unitPriceKobo,
        int stockQuantity,
        int reorderLevel,
        DateTime utcNow,
        Guid? id = null,
        bool isActive = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);

        string trimmedName = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedName) || trimmedName.Length > MaxNameLength)
        {
            throw new ArgumentException("Product name is invalid.", nameof(name));
        }

        if (unitPriceKobo <= 0L)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPriceKobo), "Unit price must be greater than zero.");
        }

        if (stockQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stockQuantity), "Stock quantity cannot be negative.");
        }

        if (reorderLevel < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(reorderLevel), "Reorder level cannot be negative.");
        }

        Guid resolvedId = id ?? Guid.NewGuid();
        if (resolvedId == Guid.Empty)
        {
            throw new ArgumentException("Product ID cannot be empty.", nameof(id));
        }

        return new Product(
            resolvedId,
            sku.Trim(),
            trimmedName,
            category,
            unitPriceKobo,
            stockQuantity,
            reorderLevel,
            isActive,
            utcNow,
            utcNow);
    }

    public DomainRuleResult UpdateDetails(
        string name,
        ProductCategory category,
        decimal unitPriceNaira,
        int stockQuantity,
        int reorderLevel,
        DateTime utcNow)
    {
        (string trimmedName, long unitPriceKobo, IReadOnlyDictionary<string, string> errors) =
            ValidateFields(name, unitPriceNaira, stockQuantity, reorderLevel);

        if (errors.Count > 0)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.Validation,
                string.Join(" ", errors.Values));
        }

        Name = trimmedName;
        Category = category;
        UnitPriceKobo = unitPriceKobo;
        StockQuantity = stockQuantity;
        ReorderLevel = reorderLevel;
        UpdatedAtUtc = utcNow;
        return DomainRuleResult.Allow();
    }

    public DomainRuleResult Restock(int quantityToAdd, DateTime utcNow)
    {
        if (quantityToAdd < 1)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.Validation,
                "Restock quantity must be at least 1");
        }

        StockQuantity += quantityToAdd;
        UpdatedAtUtc = utcNow;
        return DomainRuleResult.Allow();
    }

    public DomainRuleResult DeductStock(int quantity, DateTime utcNow)
    {
        if (!IsActive)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.DiscontinuedProduct,
                $"{Name} is discontinued and cannot be sold.");
        }

        if (quantity < 1)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.Validation,
                "Item quantity must be at least 1.");
        }

        if (quantity > StockQuantity)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.InsufficientStock,
                $"Only {StockQuantity} unit(s) of {Name} left in stock.");
        }

        StockQuantity -= quantity;
        UpdatedAtUtc = utcNow;
        return DomainRuleResult.Allow();
    }

    public DomainRuleResult RestoreStockFromVoid(int quantity, DateTime utcNow)
    {
        if (quantity < 1)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.Validation,
                "Restored quantity must be at least 1.");
        }

        StockQuantity += quantity;
        UpdatedAtUtc = utcNow;
        return DomainRuleResult.Allow();
    }

    public void SetActive(bool isActive, DateTime utcNow)
    {
        IsActive = isActive;
        UpdatedAtUtc = utcNow;
    }
}
