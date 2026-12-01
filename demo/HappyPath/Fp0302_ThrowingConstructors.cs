using System;

namespace Demo.Fp0302_ThrowingConstructors;

// The shell builds the date and the address from its input and hands the values in.
[Fprog.FunctionalCore]
public static class Parts
{
    public static DateTime Day(DateTime day) => day.Date;

    public static string Text(Uri link) => link.OriginalString;
}
