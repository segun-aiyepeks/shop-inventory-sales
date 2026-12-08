using ShopInventory.Domain.Rules;

namespace ShopInventory.Application.Results;

/// <summary>
/// Explicit application-level error categories returned without throwing for expected rejections.
/// </summary>
public enum ShopErrorKind
{
    None = 0,
    Validation = 1,
    InsufficientStock = 2,
    DiscontinuedProduct = 3,
    AlreadyVoided = 4,
    InvalidStrategy = 5,
    EmptyCart = 6,
    NotFound = 7,
    Conflict = 8
}

/// <summary>
/// Result wrapper encapsulating either a payload or an explicit failure classification and message.
/// </summary>
public sealed class ShopResult<T>
{
    private static readonly IReadOnlyDictionary<string, string> EmptyErrors =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private ShopResult(
        bool isSuccess,
        T? value,
        ShopErrorKind errorKind,
        string? errorMessage,
        IReadOnlyDictionary<string, string>? fieldErrors)
    {
        IsSuccess = isSuccess;
        Value = value;
        ErrorKind = errorKind;
        ErrorMessage = errorMessage;
        FieldErrors = fieldErrors ?? EmptyErrors;
    }

    public bool IsSuccess { get; }

    public T? Value { get; }

    public ShopErrorKind ErrorKind { get; }

    public string? ErrorMessage { get; }

    public IReadOnlyDictionary<string, string> FieldErrors { get; }

    public static ShopResult<T> Success(T value) =>
        new(true, value, ShopErrorKind.None, null, EmptyErrors);

    public static ShopResult<T> ValidationFailure(
        IReadOnlyDictionary<string, string> fieldErrors,
        string? errorMessage = null)
    {
        string message = errorMessage ?? (fieldErrors.Count > 0
            ? string.Join(" ", fieldErrors.Values)
            : "Validation failed.");
        return new(false, default, ShopErrorKind.Validation, message, fieldErrors);
    }

    public static ShopResult<T> ValidationFailure(string fieldKey, string message) =>
        ValidationFailure(new Dictionary<string, string>(StringComparer.Ordinal) { [fieldKey] = message }, message);

    public static ShopResult<T> InsufficientStock(string message) =>
        new(false, default, ShopErrorKind.InsufficientStock, message, EmptyErrors);

    public static ShopResult<T> DiscontinuedProduct(string message) =>
        new(false, default, ShopErrorKind.DiscontinuedProduct, message, EmptyErrors);

    public static ShopResult<T> AlreadyVoided(string message) =>
        new(false, default, ShopErrorKind.AlreadyVoided, message, EmptyErrors);

    public static ShopResult<T> InvalidStrategy(string message = "Selected discount strategy is not supported.") =>
        new(false, default, ShopErrorKind.InvalidStrategy, message, EmptyErrors);

    public static ShopResult<T> EmptyCart(string message = "Add at least one item to the cart before completing checkout.") =>
        new(false, default, ShopErrorKind.EmptyCart, message, EmptyErrors);

    public static ShopResult<T> NotFound(string message) =>
        new(false, default, ShopErrorKind.NotFound, message, EmptyErrors);

    public static ShopResult<T> Conflict(string message) =>
        new(false, default, ShopErrorKind.Conflict, message, EmptyErrors);

    public static ShopResult<T> FromDomainFailure(DomainRuleResult ruleResult)
    {
        string message = ruleResult.ErrorMessage ?? "Operation rejected by shop business rules.";
        return ruleResult.FailureKind switch
        {
            DomainRuleFailureKind.Validation => new(false, default, ShopErrorKind.Validation, message, EmptyErrors),
            DomainRuleFailureKind.InsufficientStock => InsufficientStock(message),
            DomainRuleFailureKind.DiscontinuedProduct => DiscontinuedProduct(message),
            DomainRuleFailureKind.AlreadyVoided => AlreadyVoided(message),
            DomainRuleFailureKind.InvalidStrategy => InvalidStrategy(message),
            DomainRuleFailureKind.EmptyCart => EmptyCart(message),
            DomainRuleFailureKind.Conflict => Conflict(message),
            _ => Conflict(message)
        };
    }

    public ShopResult<TTarget> MapFailure<TTarget>()
    {
        if (IsSuccess)
        {
            throw new InvalidOperationException("Cannot map failure from a successful result.");
        }

        return new ShopResult<TTarget>(false, default, ErrorKind, ErrorMessage, FieldErrors);
    }
}
