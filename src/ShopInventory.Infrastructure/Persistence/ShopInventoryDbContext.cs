using Microsoft.EntityFrameworkCore;
using ShopInventory.Domain.Entities;

namespace ShopInventory.Infrastructure.Persistence;

/// <summary>
/// EF Core SQLite database context for products, sales receipts, and atomic code sequences.
/// </summary>
public sealed class ShopInventoryDbContext : DbContext
{
    public ShopInventoryDbContext(DbContextOptions<ShopInventoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Sale> Sales => Set<Sale>();

    public DbSet<SaleLineItem> SaleLineItems => Set<SaleLineItem>();

    public DbSet<CodeSequence> CodeSequences => Set<CodeSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Sku)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(p => p.Name)
                .IsRequired()
                .HasMaxLength(Product.MaxNameLength);

            entity.Property(p => p.Category)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(32);

            entity.Property(p => p.UnitPriceKobo).IsRequired();
            entity.Property(p => p.StockQuantity).IsRequired();
            entity.Property(p => p.ReorderLevel).IsRequired();
            entity.Property(p => p.IsActive).IsRequired();
            entity.Property(p => p.CreatedAtUtc).IsRequired();
            entity.Property(p => p.UpdatedAtUtc).IsRequired();

            entity.HasIndex(p => p.Sku).IsUnique();
            entity.HasIndex(p => new { p.IsActive, p.Sku });
        });

        modelBuilder.Entity<Sale>(entity =>
        {
            entity.ToTable("Sales");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.ReceiptNumber)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(s => s.CustomerName)
                .HasMaxLength(Sale.MaxCustomerNameLength);

            entity.Property(s => s.PaymentMethod)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(24);

            entity.Property(s => s.DiscountStrategyCode)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(s => s.DiscountStrategyName)
                .IsRequired()
                .HasMaxLength(80);

            entity.Property(s => s.DiscountDescription)
                .IsRequired()
                .HasMaxLength(160);

            entity.Property(s => s.SubtotalKobo).IsRequired();
            entity.Property(s => s.DiscountKobo).IsRequired();
            entity.Property(s => s.VatKobo).IsRequired();
            entity.Property(s => s.TotalKobo).IsRequired();

            entity.Property(s => s.Status)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(16);

            entity.Property(s => s.CreatedAtUtc).IsRequired();
            entity.Property(s => s.VoidedAtUtc);

            entity.HasIndex(s => s.ReceiptNumber).IsUnique();
            entity.HasIndex(s => new { s.Status, s.CreatedAtUtc });

            entity.HasMany(s => s.Items)
                .WithOne()
                .HasForeignKey(i => i.SaleId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(s => s.Items)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SaleLineItem>(entity =>
        {
            entity.ToTable("SaleLineItems");
            entity.HasKey(i => i.Id);

            entity.Property(i => i.SaleId).IsRequired();
            entity.Property(i => i.ProductId).IsRequired();

            entity.Property(i => i.SkuSnapshot)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(i => i.ProductNameSnapshot)
                .IsRequired()
                .HasMaxLength(Product.MaxNameLength);

            entity.Property(i => i.UnitPriceKoboSnapshot).IsRequired();
            entity.Property(i => i.Quantity).IsRequired();
            entity.Property(i => i.LineTotalKobo).IsRequired();

            entity.HasIndex(i => i.SaleId);
        });

        modelBuilder.Entity<CodeSequence>(entity =>
        {
            entity.ToTable("CodeSequences");
            entity.HasKey(c => c.Key);
            entity.Property(c => c.Key)
                .IsRequired()
                .HasMaxLength(16)
                .ValueGeneratedNever();
            entity.Property(c => c.LastNumber).IsRequired();

            entity.HasData(
                new CodeSequence { Key = "RCP", LastNumber = 0 },
                new CodeSequence { Key = "SKU", LastNumber = 0 });
        });
    }
}
