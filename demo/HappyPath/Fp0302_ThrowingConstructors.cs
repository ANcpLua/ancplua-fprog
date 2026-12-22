using System;
using Fprog;

namespace Demo.Fp0302_ThrowingConstructors;

// Correct: the calendar check keeps DateTime total, and the shell parses the URI text so the core reads neither the
// platform's path rules nor registered scheme parsers.
[Fprog.FunctionalCore]
public static class Parts
{
    public static Option<DateTime> Day(int year, int month, int day)
        => year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new Some<DateTime>(DateTime.MinValue.AddYears(year - 1).AddMonths(month - 1).AddDays(day - 1))
            : new None();

    public static Option<Uri> Link(Option<Uri> link) => link;
}
