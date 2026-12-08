namespace ShopInventory.Domain.Enums;

/// <summary>
/// Accepted tender channels at checkout.
/// </summary>
public enum PaymentMethod
{
    Cash = 0,
    CardPos = 1,
    BankTransfer = 2
}

/// <summary>
/// Presentation-neutral display names for <see cref="PaymentMethod"/>.
/// </summary>
public static class PaymentMethodExtensions
{
    public static string ToDisplayName(this PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Cash",
        PaymentMethod.CardPos => "Card / POS",
        PaymentMethod.BankTransfer => "Bank Transfer",
        _ => method.ToString()
    };
}
