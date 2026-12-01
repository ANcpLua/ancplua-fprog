using System;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0102_HashOrder;

// An explicit comparer gives the same order in every process. Membership and size need no order at all.
[Fprog.FunctionalCore]
public static class Listing
{
    // C9: sorted before the order matters.
    public static string Joined(ImmutableHashSet<string> names) => string.Join(",", names.Order(StringComparer.Ordinal));

    // C10: a sorted dictionary has the same first key in every process.
    public static string FirstKey(ImmutableSortedDictionary<string, int> prices)
    {
        foreach (var pair in prices)
            return pair.Key;

        return "";
    }

    // C10 over the same dictionary type: its keys are distinct, so ordering them by an ordinal comparer is total.
    public static string FirstKeyOrdered(ImmutableDictionary<string, int> prices)
    {
        foreach (var pair in prices.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            return pair.Key;

        return "";
    }

    public static bool Known(ImmutableDictionary<string, int> prices, string name) => prices.ContainsKey(name);
}
