using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ShopInventory.Infrastructure.Persistence;

/// <summary>
/// Design-time factory used by EF Core tooling to inspect or scaffold migrations.
/// </summary>
public sealed class ShopInventoryDbContextFactory : IDesignTimeDbContextFactory<ShopInventoryDbContext>
{
    public ShopInventoryDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ShopInventoryDbContext>();
        optionsBuilder.UseSqlite("Data Source=shopinventory.design.db");
        return new ShopInventoryDbContext(optionsBuilder.Options);
    }
}
