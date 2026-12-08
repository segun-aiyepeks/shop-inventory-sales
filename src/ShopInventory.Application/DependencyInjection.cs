using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Services;
using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Pricing.Strategies;

namespace ShopInventory.Application;

/// <summary>
/// Registers pluggable discount strategies and Application-layer inventory/sales services.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);

        // Stateless Strategy Pattern implementations in display order
        services.AddSingleton<IDiscountStrategy, NoDiscountStrategy>();
        services.AddSingleton<IDiscountStrategy, PercentageDiscountStrategy>();
        services.AddSingleton<IDiscountStrategy, FixedAmountDiscountStrategy>();
        services.AddSingleton<IDiscountStrategy, BulkThresholdDiscountStrategy>();
        services.AddSingleton<IDiscountStrategy, BuyTwoGetOneFreeStrategy>();
        services.AddSingleton<IDiscountStrategyResolver, DiscountStrategyResolver>();

        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<ISalesService, SalesService>();

        return services;
    }
}
