using System;

namespace Demo.Fp0302_ThrowingConstructors;

[Fprog.FunctionalCore]
public static class Parts
{
    // B8: ArgumentOutOfRangeException for a day such as 30 February.
    public static DateTime Day(int year, int month, int day) => new DateTime(year, month, day); // expect: FP0302

    // B9: UriFormatException when the text is no URI. The parser also reads registered schemes and the platform.
    public static Uri Link(string text) => new Uri(text); // expect: FP0102, FP0302
}
