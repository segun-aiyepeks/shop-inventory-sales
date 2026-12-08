using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopInventory.Application.Abstractions;
using ShopInventory.Infrastructure.Persistence;

namespace ShopInventory.Infrastructure;

/// <summary>
/// Registers EF Core SQLite persistence and repositories into the DI container.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<ShopInventoryDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddScoped<IProductRepository, EfProductRepository>();
        services.AddScoped<ISaleRepository, EfSaleRepository>();

        return services;
    }
}
