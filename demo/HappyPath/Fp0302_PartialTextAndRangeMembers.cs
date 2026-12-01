using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fprog;

namespace Demo.Fp0302_PartialTextAndRangeMembers;

[Fprog.FunctionalCore]
public static class Text
{
    public static Option<string> Tail(string text, int start)
        => start >= 0 && start <= text.Length ? new Some<string>(text.Substring(start)) : new None();

    public static Option<IEnumerable<int>> FirstNumbers(int count)
        => count >= 0 ? new Some<IEnumerable<int>>(Enumerable.Range(0, count)) : new None();

    // The compiler checks an interpolated string's holes against its arguments.
    public static string Fill(string label, int value) => string.Create(CultureInfo.InvariantCulture, $"{label}: {value}");
}
