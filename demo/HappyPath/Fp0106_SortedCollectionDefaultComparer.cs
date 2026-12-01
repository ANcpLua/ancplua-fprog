using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0106_SortedCollectionDefaultComparer;

// StringComparer.Ordinal sorts by UTF-16 code unit, so z, a-umlaut, a, B come out as B,a,z,a-umlaut in every culture.
[Fprog.FunctionalCore]
public static class Glossary
{
    // S1
    public static ImmutableSortedSet<string> Sorted(ImmutableArray<string> names) => names.ToImmutableSortedSet(StringComparer.Ordinal);

    // S2: SetItems keeps the last length of a repeated name, so no key can collide.
    public static ImmutableSortedDictionary<string, int> Lengths(ImmutableArray<string> names)
        => ImmutableSortedDictionary.Create<string, int>(StringComparer.Ordinal)
            .SetItems(names.Select(static name => KeyValuePair.Create(name, name.Length)));

    // S2 through the empty instance, given the comparer first.
    public static ImmutableSortedSet<string> NamesFromEmpty(ImmutableArray<string> names)
        => ImmutableSortedSet<string>.Empty.WithComparer(StringComparer.Ordinal).Union(names);

    // S3
    public static ImmutableSortedSet<string> Letters() => ImmutableSortedSet.Create(StringComparer.Ordinal, "z", "ä", "a", "B");
}
