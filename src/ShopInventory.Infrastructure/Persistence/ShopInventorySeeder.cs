using Microsoft.EntityFrameworkCore;
using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Pricing;
using ShopInventory.Domain.Pricing.Strategies;

namespace ShopInventory.Infrastructure.Persistence;

/// <summary>
/// Idempotent database seeder matching the initial 10-product catalog and 2 sample receipts.
/// </summary>
public static class ShopInventorySeeder
{
    public static async Task SeedIfEmptyAsync(ShopInventoryDbContext dbContext, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        if (await dbContext.Products.AnyAsync(ct) || await dbContext.Sales.AnyAsync(ct))
        {
            return;
        }

        DateTime baseUtc = new(2026, 2, 10, 9, 0, 0, DateTimeKind.Utc);

        var p1 = Product.Create("SKU-0001", "Peak Evaporated Milk (6-Pack)", ProductCategory.Beverages, 480_000, 24, 6, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333001"));
        var p2 = Product.Create("SKU-0002", "Golden Penny Semovita 5kg", ProductCategory.Groceries, 750_000, 18, 5, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333002"));
        var p3 = Product.Create("SKU-0003", "Maltina Classic Can (24-Pack)", ProductCategory.Beverages, 1_180_000, 12, 4, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333003"));
        var p4 = Product.Create("SKU-0004", "Mama Gold Parboiled Rice 10kg", ProductCategory.Groceries, 1_950_000, 9, 4, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333004"));
        var p5 = Product.Create("SKU-0005", "Oraimo 20,000mAh Power Bank", ProductCategory.Electronics, 2_450_000, 7, 3, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333005"));
        var p6 = Product.Create("SKU-0006", "Nivea Radiant & Beauty Lotion 400ml", ProductCategory.PersonalCare, 490_000, 4, 5, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333006"));
        var p7 = Product.Create("SKU-0007", "Devon's King Vegetable Oil 3L", ProductCategory.Groceries, 1_120_000, 14, 4, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333007"));
        var p8 = Product.Create("SKU-0008", "Sunlight 2-in-1 Detergent 900g", ProductCategory.Household, 285_000, 30, 8, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333008"));
        var p9 = Product.Create("SKU-0009", "A4 Copier Paper (500 Sheets)", ProductCategory.Stationery, 650_000, 0, 5, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333009"));
        var p10 = Product.Create("SKU-0010", "Anker USB-C Fast Charging Cable", ProductCategory.Electronics, 850_000, 15, 4, baseUtc, Guid.Parse("33333333-3333-3333-3333-333333333010"));

        dbContext.Products.AddRange(p1, p2, p3, p4, p5, p6, p7, p8, p9, p10);

        Guid sale1Id = Guid.Parse("44444444-4444-4444-4444-444444444001");
        PricingBreakdown pricing1 = CheckoutPricer.Price(
            [
                new DiscountLineItem(p3.Id, p3.Sku, p3.Name, p3.UnitPriceKobo, 1),
                new DiscountLineItem(p5.Id, p5.Sku, p5.Name, p5.UnitPriceKobo, 1)
            ],
            new BulkThresholdDiscountStrategy());

        Sale sale1 = Sale.Create(
            "RCP-0001",
            "Chinedu Okafor",
            PaymentMethod.CardPos,
            pricing1,
            [
                SaleLineItem.Create(sale1Id, p3.Id, p3.Sku, p3.Name, p3.UnitPriceKobo, 1, Guid.Parse("55555555-5555-5555-5555-555555555001")),
                SaleLineItem.Create(sale1Id, p5.Id, p5.Sku, p5.Name, p5.UnitPriceKobo, 1, Guid.Parse("55555555-5555-5555-5555-555555555002"))
            ],
            baseUtc.AddHours(2),
            sale1Id);

        Guid sale2Id = Guid.Parse("44444444-4444-4444-4444-444444444002");
        PricingBreakdown pricing2 = CheckoutPricer.Price(
            [
                new DiscountLineItem(p1.Id, p1.Sku, p1.Name, p1.UnitPriceKobo, 3)
            ],
            new NoDiscountStrategy());

        Sale sale2 = Sale.Create(
            "RCP-0002",
            null,
            PaymentMethod.BankTransfer,
            pricing2,
            [
                SaleLineItem.Create(sale2Id, p1.Id, p1.Sku, p1.Name, p1.UnitPriceKobo, 3, Guid.Parse("55555555-5555-5555-5555-555555555003"))
            ],
            baseUtc.AddHours(4),
            sale2Id);

        dbContext.Sales.AddRange(sale1, sale2);

        CodeSequence? skuSequence = await dbContext.CodeSequences.FirstOrDefaultAsync(s => s.Key == "SKU", ct);
        if (skuSequence is null)
        {
            dbContext.CodeSequences.Add(new CodeSequence { Key = "SKU", LastNumber = 10 });
        }
        else
        {
            skuSequence.LastNumber = Math.Max(skuSequence.LastNumber, 10);
        }

        CodeSequence? rcpSequence = await dbContext.CodeSequences.FirstOrDefaultAsync(s => s.Key == "RCP", ct);
        if (rcpSequence is null)
        {
            dbContext.CodeSequences.Add(new CodeSequence { Key = "RCP", LastNumber = 2 });
        }
        else
        {
            rcpSequence.LastNumber = Math.Max(rcpSequence.LastNumber, 2);
        }

        await dbContext.SaveChangesAsync(ct);
    }
}
