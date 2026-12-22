using System;
using System.Globalization;
using Fprog;

namespace Demo.Fp0302_ParseExactAndConvert;

[Fprog.FunctionalCore]
public static class ImportDates
{
    public static Option<DateTime> Year(string text)
        => DateTime.TryParseExact(text, "yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var year)
            ? new Some<DateTime>(year)
            : new None();

    public static Option<int> Quantity(string text)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity)
            ? new Some<int>(quantity)
            : new None();
}
