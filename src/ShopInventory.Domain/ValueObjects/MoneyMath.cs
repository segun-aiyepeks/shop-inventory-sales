using System.Globalization;

namespace ShopInventory.Domain.ValueObjects;

/// <summary>
/// Exact Nigerian Naira / Kobo integer minor-unit arithmetic and validation helpers.
/// Never uses binary floating-point (<c>double</c> or <c>float</c>).
/// </summary>
public static class MoneyMath
{
    public const long KoboPerNaira = 100L;
    public const decimal VatRate = 0.075m;
    public const decimal MaxUnitPriceNaira = 100_000_000m;

    private static readonly CultureInfo FormattingCulture = CultureInfo.GetCultureInfo("en-NG");

    public static bool HasMoreThanTwoDecimalPlaces(decimal naira)
    {
        decimal scaled = naira * KoboPerNaira;
        return decimal.Truncate(scaled) != scaled;
    }

    public static bool TryNairaToKobo(decimal naira, out long kobo, out string? errorMessage)
    {
        if (naira <= 0m)
        {
            kobo = 0L;
            errorMessage = "Unit price must be greater than ₦0.00";
            return false;
        }

        if (naira > MaxUnitPriceNaira)
        {
            kobo = 0L;
            errorMessage = $"Unit price cannot exceed ₦{MaxUnitPriceNaira:N2}.";
            return false;
        }

        if (HasMoreThanTwoDecimalPlaces(naira))
        {
            kobo = 0L;
            errorMessage = "Unit price cannot have more than 2 decimal places (1 kobo precision).";
            return false;
        }

        kobo = (long)(naira * KoboPerNaira);
        errorMessage = null;
        return true;
    }

    public static decimal KoboToNaira(long kobo) => kobo / (decimal)KoboPerNaira;

    public static string FormatNaira(long kobo) =>
        string.Format(FormattingCulture, "₦{0:N2}", KoboToNaira(kobo));

    public static long ApplyPercentageKobo(long baseKobo, decimal rate)
    {
        if (baseKobo <= 0L || rate <= 0m)
        {
            return 0L;
        }

        return (long)Math.Round(baseKobo * rate, 0, MidpointRounding.AwayFromZero);
    }

    public static long CalculateVatKobo(long netAfterDiscountKobo)
    {
        if (netAfterDiscountKobo <= 0L)
        {
            return 0L;
        }

        return ApplyPercentageKobo(netAfterDiscountKobo, VatRate);
    }
}
