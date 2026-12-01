using System;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0102_HashOrder;

// An explicit comparer gives the same order in every process.
[Fprog.FunctionalCore]
public static class Listing
{
    // C9: sorted before the order matters.
    public static string Joined(ImmutableHashSet<string> names) => string.Join(",", names.Order(StringComparer.Ordinal));

    // C10: the keys of a dictionary are distinct, so ordering them by an ordinal comparer is total.
    public static string FirstKey(ImmutableDictionary<string, int> prices)
    {
        foreach (var pair in prices.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            return pair.Key;

        return "";
    }

    // C10 with a sorted dictionary: it enumerates in the order of its own comparer in every process.
    internal static string FirstKeySorted(ImmutableSortedDictionary<string, int> prices)
    {
        foreach (var pair in prices)
            return pair.Key;

        return "";
    }
}
