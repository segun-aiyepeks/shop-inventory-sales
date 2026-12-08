namespace ShopInventory.Domain.Rules;

/// <summary>
/// Classifies why a domain rule rejected an inventory or sales operation.
/// </summary>
public enum DomainRuleFailureKind
{
    None = 0,
    Validation = 1,
    InsufficientStock = 2,
    DiscontinuedProduct = 3,
    AlreadyVoided = 4,
    InvalidStrategy = 5,
    EmptyCart = 6,
    Conflict = 7
}

/// <summary>
/// Explicit outcome returned by domain invariant checks without throwing for expected rejections.
/// </summary>
public readonly record struct DomainRuleResult(
    bool IsAllowed,
    string? ErrorMessage,
    DomainRuleFailureKind FailureKind = DomainRuleFailureKind.None)
{
    public static DomainRuleResult Allow() => new(true, null, DomainRuleFailureKind.None);

    public static DomainRuleResult Reject(DomainRuleFailureKind kind, string message) =>
        new(false, message, kind);
}
