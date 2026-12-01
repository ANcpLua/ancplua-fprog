using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

namespace Demo.Fp0302_FactsAtTheCall;

// Each call below can fail for some arguments, and the arguments here are not among them: int is comparable, a
// reference type gives null for an empty source, the formats are constants the types accept, the date and the address
// are constants that construct, and the keys are distinct constants.
[Fprog.FunctionalCore]
public static class Report
{
    public static ImmutableArray<int> Sorted(ImmutableArray<int> scores) => scores.Sort();

    public static string Shortest(ImmutableArray<string> names) => names.MinBy(static name => name.Length) ?? "";

    public static string Total(decimal amount, int count)
        => string.Format(CultureInfo.InvariantCulture, "{0} items: {1}", count, amount.ToString("N2", CultureInfo.InvariantCulture));

    public static DateTime Start() => new DateTime(2026, 1, 1);

    public static Uri Home() => new Uri("https://example.com");

    public static ImmutableDictionary<string, int> Limits() => ImmutableDictionary<string, int>.Empty.Add("low", 1).Add("high", 9);
}
