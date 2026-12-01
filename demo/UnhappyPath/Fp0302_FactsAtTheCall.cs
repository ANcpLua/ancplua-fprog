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

    // The format arrives at run time; "Q" or an unbalanced quote throws.
    public static string Total(decimal amount, string format) => amount.ToString(format, CultureInfo.InvariantCulture); // expect: FP0302

    // There is no 30 February.
    public static DateTime Start() => new DateTime(2026, 2, 30); // expect: FP0302

    // The second Add of "low" throws.
    public static ImmutableDictionary<string, int> Limits() => ImmutableDictionary<string, int>.Empty.Add("low", 1).Add("low", 9); // expect: FP0302

    // An encoding from the caller can carry an exception fallback, which throws for invalid bytes.
    public static string Label(Encoding encoding, byte[] bytes) => encoding.GetString(bytes); // expect: FP0302

    // A path without '/' gives -1, and Substring(-1) throws.
    public static string FileName(string path) => path.Substring(path.LastIndexOf('/')); // expect: FP0302
}
