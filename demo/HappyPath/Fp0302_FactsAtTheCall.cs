using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Unicode;
using Fprog;

namespace Demo.Fp0302_FactsAtTheCall;

[Fprog.FunctionalCore]
public sealed record Parcel(int Weight);

// Each call below can fail for some arguments, and the arguments here are not among them: the comparison orders
// parcels by weight, an empty source gives None before MinBy runs, "{0}: {1:F2}" is a constant composite format
// that accepts its arguments, 2026-02-01 is a constant date that constructs, "low" is a distinct constant key on an
// empty dictionary, bytes that Utf8.IsValid accepts decode with Encoding.UTF8 as the strict decoder decodes them, and a
// '/' that LastIndexOf found lies inside the path.
[Fprog.FunctionalCore]
public static class Report
{
    public static ImmutableArray<Parcel> Sorted(ImmutableArray<Parcel> parcels)
        => parcels.Sort(static (left, right) => left.Weight.CompareTo(right.Weight));

    public static Option<(string Name, int Weight)> Lightest(ImmutableArray<(string Name, int Weight)> parcels)
        => parcels.IsDefaultOrEmpty
            ? new None()
            : new Some<(string Name, int Weight)>(parcels.MinBy(static parcel => parcel.Weight));

    public static string Total(string label, decimal amount)
        => string.Format(CultureInfo.InvariantCulture, "{0}: {1:F2}", label, amount);

    public static Option<DateTime> Start(int day)
        => day >= 1 && day <= DateTime.DaysInMonth(2026, 2)
            ? new Some<DateTime>(new DateTime(2026, 2, 1).AddDays(day - 1))
            : new None();

    public static Option<ImmutableDictionary<string, int>> Limits(string key, int value)
    {
        var limits = ImmutableDictionary<string, int>.Empty.Add("low", 1);
        return limits.TryGetValue(key, out var existing) && existing != value
            ? new None()
            : new Some<ImmutableDictionary<string, int>>(limits.SetItem(key, value));
    }

    public static Option<string> Label(byte[] bytes)
        => Utf8.IsValid(bytes) ? new Some<string>(Encoding.UTF8.GetString(bytes)) : new None();

    public static Option<string> Directory(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash >= 0 ? new Some<string>(path.Substring(0, slash)) : new None();
    }
}
