using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Domain.Pricing;

namespace ShopInventory.Application.Services;

/// <summary>
/// Resolves registered <see cref="IDiscountStrategy"/> implementations in registration order.
/// </summary>
public sealed class DiscountStrategyResolver : IDiscountStrategyResolver
{
    private readonly IReadOnlyList<IDiscountStrategy> _strategies;
    private readonly IReadOnlyDictionary<string, IDiscountStrategy> _byCode;

    public DiscountStrategyResolver(IEnumerable<IDiscountStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);

        _strategies = strategies.ToArray();
        _byCode = _strategies.ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<DiscountStrategyDto> GetAvailableStrategies() =>
        _strategies
            .Select(s => new DiscountStrategyDto(s.Code, s.DisplayName, s.Description))
            .ToArray();

    public IDiscountStrategy? Resolve(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        return _byCode.TryGetValue(code.Trim(), out IDiscountStrategy? strategy)
            ? strategy
            : null;
    }
}
