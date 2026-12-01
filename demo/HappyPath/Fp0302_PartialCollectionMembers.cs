using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Fprog;

namespace Demo.Fp0302_PartialCollectionMembers;

// Correct: where ToImmutableDictionary, RemoveAt and Add threw, the result is None; every other input gives what they
// returned.
[Fprog.FunctionalCore]
public static class Catalog
{
    public static Option<ImmutableDictionary<string, int>> Lengths(ImmutableArray<string> names)
        => names.Distinct().Count() == names.Length
            ? new Some<ImmutableDictionary<string, int>>(ImmutableDictionary<string, int>.Empty.SetItems(
                names.Select(static name => KeyValuePair.Create(name, name.Length))))
            : new None();

    public static Option<ImmutableArray<int>> Without(ImmutableArray<int> values, int index)
        => index >= 0 && index < values.Length ? new Some<ImmutableArray<int>>(values.RemoveAt(index)) : new None();

    // Add accepted a name that was there with the same price and threw for another price.
    public static Option<ImmutableDictionary<string, int>> Register(
        ImmutableDictionary<string, int> prices, string name)
        => prices.TryGetValue(name, out var price) && price != 1
            ? new None()
            : new Some<ImmutableDictionary<string, int>>(prices.SetItem(name, 1));
}
