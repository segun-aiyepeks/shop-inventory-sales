using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Rules;

namespace ShopInventory.Domain.Entities;

/// <summary>
/// Completed or voided POS sales receipt with immutable line-item pricing snapshots.
/// </summary>
public sealed class Sale
{
    public const int MaxCustomerNameLength = 100;

    private readonly List<SaleLineItem> _items = [];

    private Sale()
    {
        ReceiptNumber = string.Empty;
        DiscountStrategyCode = string.Empty;
        DiscountStrategyName = string.Empty;
        DiscountDescription = string.Empty;
    }

    private Sale(
        Guid id,
        string receiptNumber,
        string? customerName,
        PaymentMethod paymentMethod,
        string discountStrategyCode,
        string discountStrategyName,
        string discountDescription,
        long subtotalKobo,
        long discountKobo,
        long vatKobo,
        long totalKobo,
        SaleStatus status,
        DateTime createdAtUtc,
        DateTime? voidedAtUtc,
        IEnumerable<SaleLineItem> items)
    {
        Id = id;
        ReceiptNumber = receiptNumber;
        CustomerName = customerName;
        PaymentMethod = paymentMethod;
        DiscountStrategyCode = discountStrategyCode;
        DiscountStrategyName = discountStrategyName;
        DiscountDescription = discountDescription;
        SubtotalKobo = subtotalKobo;
        DiscountKobo = discountKobo;
        VatKobo = vatKobo;
        TotalKobo = totalKobo;
        Status = status;
        CreatedAtUtc = createdAtUtc;
        VoidedAtUtc = voidedAtUtc;
        _items.AddRange(items);
    }

    public Guid Id { get; private set; }

    public string ReceiptNumber { get; private set; }

    public string? CustomerName { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public string DiscountStrategyCode { get; private set; }

    public string DiscountStrategyName { get; private set; }

    public string DiscountDescription { get; private set; }

    public long SubtotalKobo { get; private set; }

    public long DiscountKobo { get; private set; }

    public long VatKobo { get; private set; }

    public long TotalKobo { get; private set; }

    public SaleStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? VoidedAtUtc { get; private set; }

    public IReadOnlyList<SaleLineItem> Items => _items;

    public static (string? NormalizedCustomerName, string? ErrorMessage) ValidateCustomerName(string? customerName)
    {
        if (string.IsNullOrWhiteSpace(customerName))
        {
            return (null, null);
        }

        string trimmed = customerName.Trim();
        if (trimmed.Length > MaxCustomerNameLength)
        {
            return (null, $"Customer name cannot exceed {MaxCustomerNameLength} characters");
        }

        return (trimmed, null);
    }

    public static Sale Create(
        string receiptNumber,
        string? customerName,
        PaymentMethod paymentMethod,
        PricingBreakdown pricing,
        IReadOnlyList<SaleLineItem> items,
        DateTime utcNow,
        Guid? id = null,
        SaleStatus status = SaleStatus.Completed,
        DateTime? voidedAtUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(receiptNumber);
        ArgumentNullException.ThrowIfNull(pricing);
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
        {
            throw new ArgumentException("A sale must contain at least one line item.", nameof(items));
        }

        (string? normalizedCustomer, string? customerError) = ValidateCustomerName(customerName);
        if (customerError is not null)
        {
            throw new ArgumentException(customerError, nameof(customerName));
        }

        Guid resolvedId = id ?? Guid.NewGuid();
        if (resolvedId == Guid.Empty)
        {
            throw new ArgumentException("Sale ID cannot be empty.", nameof(id));
        }

        return new Sale(
            resolvedId,
            receiptNumber.Trim(),
            normalizedCustomer,
            paymentMethod,
            pricing.StrategyCode,
            pricing.StrategyName,
            pricing.DiscountSummary,
            pricing.SubtotalKobo,
            pricing.DiscountKobo,
            pricing.VatKobo,
            pricing.TotalKobo,
            status,
            utcNow,
            voidedAtUtc,
            items);
    }

    public DomainRuleResult Void(DateTime utcNow)
    {
        if (Status == SaleStatus.Voided)
        {
            return DomainRuleResult.Reject(
                DomainRuleFailureKind.AlreadyVoided,
                $"Receipt {ReceiptNumber} has already been voided.");
        }

        Status = SaleStatus.Voided;
        VoidedAtUtc = utcNow;
        return DomainRuleResult.Allow();
    }
}
