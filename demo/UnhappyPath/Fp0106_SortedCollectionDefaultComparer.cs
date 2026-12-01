using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0106_SortedCollectionDefaultComparer;

// Without a comparer these collections sort strings by the current culture. The letters z, a-umlaut, a, B
// come out as a,B,z,a-umlaut under sv-SE and as a,a-umlaut,B,z under de-DE.
[Fprog.FunctionalCore]
public static class Glossary
{
    // S1
    public static ImmutableSortedSet<string> Sorted(ImmutableArray<string> names) => names.ToImmutableSortedSet(); // expect: FP0106

    // S2: a repeated name also makes ToImmutableSortedDictionary throw.
    public static ImmutableSortedDictionary<string, int> Lengths(ImmutableArray<string> names)
        => names.ToImmutableSortedDictionary(name => name, name => name.Length); // expect: FP0106, FP0302

    // S2 through the empty instance, which sorts by the current culture as well.
    public static ImmutableSortedDictionary<string, int> LengthsFromEmpty(ImmutableArray<string> names)
        => ImmutableSortedDictionary<string, int>.Empty.SetItems(names.Select(static name => KeyValuePair.Create(name, name.Length))); // expect: FP0106

    // S3
    public static ImmutableSortedSet<string> Letters() => ImmutableSortedSet.Create("z", "ä", "a", "B"); // expect: FP0106
}
