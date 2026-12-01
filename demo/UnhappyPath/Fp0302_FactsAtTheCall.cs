using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Demo.Fp0302_FactsAtTheCall;

[Fprog.FunctionalCore]
public sealed record Parcel(int Weight);

[Fprog.FunctionalCore]
public static class Report
{
    // Parcel has no IComparable: the default comparer throws for two parcels.
    public static ImmutableArray<Parcel> Sorted(ImmutableArray<Parcel> parcels) => parcels.Sort(); // expect: FP0302

    // A value type gives no null for an empty source, so MinBy throws there.
    public static (string, int) Lightest(ImmutableArray<(string Name, int Weight)> parcels) => parcels.MinBy(static parcel => parcel.Weight); // expect: FP0302

    // A caller's label can contain '{' or '}', so passing it in the composite format throws FormatException.
    public static string Total(string label, decimal amount)
        => string.Format(CultureInfo.InvariantCulture, label + ": {0:F2}", amount); // expect: FP0302

    // A runtime day can lie outside February 2026, so the constructor throws.
    public static DateTime Start(int day) => new DateTime(2026, 2, day); // expect: FP0302

    // The first Add has a distinct constant key on an empty dictionary; the second takes a key that may already be "low".
    public static ImmutableDictionary<string, int> Limits(string key, int value)
        => ImmutableDictionary<string, int>.Empty.Add("low", 1).Add(key, value); // expect: FP0302

    // UTF8Encoding with throwOnInvalidBytes throws for invalid UTF-8 bytes.
    public static string Label(byte[] bytes) => new UTF8Encoding(false, true).GetString(bytes); // expect: FP0302

    // A path without '/' gives -1, and Substring(0, -1) throws.
    public static string Directory(string path) => path.Substring(0, path.LastIndexOf('/')); // expect: FP0302
}
