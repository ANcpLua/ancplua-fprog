using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Demo.Fp0302_PartialTextAndRangeMembers;

[Fprog.FunctionalCore]
public static class Text
{
    // B4: ArgumentOutOfRangeException when start lies beyond the text.
    public static string Tail(string text, int start) => text.Substring(start); // expect: FP0302

    // B12: ArgumentOutOfRangeException when count is negative.
    public static IEnumerable<int> FirstNumbers(int count) => Enumerable.Range(0, count); // expect: FP0302

    // B13: FormatException when label holds a brace such as "{1}".
    public static string Fill(string label, int value) => string.Format(CultureInfo.InvariantCulture, label + ": {0}", value); // expect: FP0302
}
