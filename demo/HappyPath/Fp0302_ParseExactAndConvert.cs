using System;
using System.Globalization;
using Fprog;

namespace Demo.Fp0302_ParseExactAndConvert;

[Fprog.FunctionalCore]
public static class ImportDates
{
    public static Option<DateTime> Year(string text)
        => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is >= 1 and <= 9999
            ? new Some<DateTime>(DateTime.MinValue.AddYears(year - 1))
            : new None();

    public static Option<int> Quantity(string text)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity)
            ? new Some<int>(quantity)
            : new None();
}
