namespace ShopInventory.Domain.Pricing;

/// <summary>
/// Pluggable checkout discount Strategy contract.
/// </summary>
public interface IDiscountStrategy
{
    string Code { get; }

    string DisplayName { get; }

    string Description { get; }

    DiscountOutcome Calculate(DiscountContext context);
}
