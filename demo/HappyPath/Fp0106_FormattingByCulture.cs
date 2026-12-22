using System.Globalization;

namespace Demo.Fp0106_FormattingByCulture;

[Fprog.FunctionalCore]
public static class Invoice
{
    public static string Price(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"{amount:C}");
    public static string Summary(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"Pay {amount:C}");
}
