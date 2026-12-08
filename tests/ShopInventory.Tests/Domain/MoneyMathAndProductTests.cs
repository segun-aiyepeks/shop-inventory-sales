using ShopInventory.Domain.Entities;
using ShopInventory.Domain.Enums;
using ShopInventory.Domain.Rules;
using ShopInventory.Domain.ValueObjects;

namespace ShopInventory.Tests.Domain;

public sealed class MoneyMathAndProductTests
{
    private static readonly DateTime BaseUtc = new(2026, 2, 10, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(4800.50, 480050)]
    [InlineData(100.000, 10000)]
    [InlineData(0.01, 1)]
    public void TryNairaToKobo_AcceptsUpToTwoDecimalPlaces(decimal naira, long expectedKobo)
    {
        bool ok = MoneyMath.TryNairaToKobo(naira, out long kobo, out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(expectedKobo, kobo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    [InlineData(100.555)]
    [InlineData(0.001)]
    public void TryNairaToKobo_RejectsNonPositiveAndSubKoboPrecision(decimal invalidNaira)
    {
        bool ok = MoneyMath.TryNairaToKobo(invalidNaira, out long kobo, out string? error);

        Assert.False(ok);
        Assert.Equal(0L, kobo);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void VatAndPercentage_UseAwayFromZeroKoboRounding()
    {
        // 140 kobo * 7.5% = 10.5 kobo -> rounds AwayFromZero to 11 kobo (Banker's ToEven would yield 10)
        Assert.Equal(11L, MoneyMath.CalculateVatKobo(140L));
        // 105 kobo * 10% = 10.5 kobo -> rounds AwayFromZero to 11 kobo
        Assert.Equal(11L, MoneyMath.ApplyPercentageKobo(105L, 0.10m));
    }

    [Fact]
    public void ProductValidationAndMutations_EnforceBoundsStockAndArchiveRules()
    {
        (_, _, IReadOnlyDictionary<string, string> blankErrors) = Product.ValidateFields("  ", 0m, -1, -2);
        Assert.Equal("Product name is required", blankErrors[nameof(Product.Name)]);
        Assert.Equal("Unit price must be greater than ₦0.00", blankErrors[Product.UnitPriceFieldKey]);
        Assert.Equal("Stock quantity cannot be negative", blankErrors[nameof(Product.StockQuantity)]);
        Assert.Equal("Reorder level cannot be negative", blankErrors[nameof(Product.ReorderLevel)]);

        (_, _, IReadOnlyDictionary<string, string> maxErrors) =
            Product.ValidateFields(new string('P', Product.MaxNameLength + 1), 100.123m, 0, 0);
        Assert.Contains("exceed 120", maxErrors[nameof(Product.Name)], StringComparison.Ordinal);
        Assert.Contains("2 decimal", maxErrors[Product.UnitPriceFieldKey], StringComparison.Ordinal);

        Product product = Product.Create("SKU-0050", "Milo Tin 400g", ProductCategory.Beverages, 350_000L, 5, 2, BaseUtc);

        Assert.False(product.Restock(0, BaseUtc).IsAllowed);
        Assert.True(product.Restock(5, BaseUtc.AddMinutes(1)).IsAllowed);
        Assert.Equal(10, product.StockQuantity);

        DomainRuleResult tooMany = product.DeductStock(11, BaseUtc.AddMinutes(2));
        Assert.False(tooMany.IsAllowed);
        Assert.Equal(DomainRuleFailureKind.InsufficientStock, tooMany.FailureKind);

        Assert.True(product.DeductStock(4, BaseUtc.AddMinutes(3)).IsAllowed);
        Assert.Equal(6, product.StockQuantity);

        // Discontinue blocks new checkout deductions, but void restock still works
        product.SetActive(false, BaseUtc.AddMinutes(4));
        DomainRuleResult discontinued = product.DeductStock(1, BaseUtc.AddMinutes(5));
        Assert.False(discontinued.IsAllowed);
        Assert.Equal(DomainRuleFailureKind.DiscontinuedProduct, discontinued.FailureKind);

        Assert.True(product.RestoreStockFromVoid(4, BaseUtc.AddMinutes(6)).IsAllowed);
        Assert.Equal(10, product.StockQuantity);
    }
}
