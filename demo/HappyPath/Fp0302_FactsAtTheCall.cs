using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Fprog;

namespace Demo.Fp0302_FactsAtTheCall;

[Fprog.FunctionalCore]
public sealed record Parcel(int Weight);

// Each call below can fail for some arguments, and the arguments here are not among them: the comparison orders
// parcels by weight, an empty source gives None before MinBy runs, the formats are the types' defaults, the dates and
// the keys are constants that construct, Encoding.UTF8 replaces invalid bytes, and a '/' that LastIndexOf found lies
// inside the path. There is no 30 February, so Start returns None, and a path without '/' gives None as well.
[Fprog.FunctionalCore]
public static class Report
{
    public static ImmutableArray<Parcel> Sorted(ImmutableArray<Parcel> parcels)
        => parcels.Sort(static (left, right) => left.Weight.CompareTo(right.Weight));

    public static Option<(string Name, int Weight)> Lightest(ImmutableArray<(string Name, int Weight)> parcels)
        => parcels.IsDefaultOrEmpty
            ? new None()
            : new Some<(string Name, int Weight)>(parcels.MinBy(static parcel => parcel.Weight));

    public static string Total(decimal amount) => amount.ToString(CultureInfo.InvariantCulture);

    public static Option<DateTime> Start()
        => 30 <= DateTime.DaysInMonth(2026, 2) ? new Some<DateTime>(new DateTime(2026, 2, 1).AddDays(29)) : new None();

    public static ImmutableDictionary<string, int> Limits() => ImmutableDictionary<string, int>.Empty.Add("low", 1).Add("high", 9);

    public static string Label(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    public static Option<string> FileName(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash >= 0 ? new Some<string>(path.Substring(slash)) : new None();
    }
}
