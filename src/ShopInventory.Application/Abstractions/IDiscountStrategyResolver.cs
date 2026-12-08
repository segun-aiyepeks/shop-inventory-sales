using ShopInventory.Application.Models;
using ShopInventory.Domain.Pricing;

namespace ShopInventory.Application.Abstractions;

/// <summary>
/// Resolves registered checkout <see cref="IDiscountStrategy"/> implementations by strategy code.
/// </summary>
public interface IDiscountStrategyResolver
{
    IReadOnlyList<DiscountStrategyDto> GetAvailableStrategies();

    IDiscountStrategy? Resolve(string? code);
}
