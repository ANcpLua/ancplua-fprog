using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Demo.Fp0302_FactsAtTheCall;

// Each call below can fail for some arguments, and the arguments here are not among them: int is comparable, a
// reference type gives null for an empty source, the formats are constants the types accept, the date and the address
// are constants that construct, the keys are distinct constants, Encoding.UTF8 replaces invalid bytes, and
// LastIndexOf('/') + 1 lies between 0 and the length of the path.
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

    public static string Label(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    public static string FileName(string path) => path.Substring(path.LastIndexOf('/') + 1);
}
