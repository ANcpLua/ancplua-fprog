using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Demo.Fp0302_PartialTextAndRangeMembers;

[Fprog.FunctionalCore]
public static class Text
{
    public static string Tail(string text, int start) => start >= 0 && start <= text.Length ? text.Substring(start) : "";

    public static string Prefix(string text) => text.Length >= 3 ? text.Substring(0, 3) : text;

    public static IEnumerable<int> FirstNumbers(int count) => count >= 0 ? Enumerable.Range(0, count) : [];

    // The compiler checks an interpolated string's holes against its arguments.
    public static string Fill(int value) => string.Create(CultureInfo.InvariantCulture, $"{value} items");
}
