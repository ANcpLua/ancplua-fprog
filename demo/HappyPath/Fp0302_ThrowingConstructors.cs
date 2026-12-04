using System;
using Fprog;

namespace Demo.Fp0302_ThrowingConstructors;

// Correct: where the constructors threw, the result is None; every other input gives the same date or address.
[Fprog.FunctionalCore]
public static class Parts
{
    public static Option<DateTime> Day(int year, int month, int day)
        => year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new Some<DateTime>(DateTime.MinValue.AddYears(year - 1).AddMonths(month - 1).AddDays(day - 1))
            : new None();

    public static Option<Uri> Link(string text)
        => Uri.TryCreate(text, UriKind.Absolute, out var link) ? new Some<Uri>(link) : new None();
}
