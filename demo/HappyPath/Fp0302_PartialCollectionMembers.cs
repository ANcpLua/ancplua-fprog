using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0302_PartialCollectionMembers;

[Fprog.FunctionalCore]
public static class Catalog
{
    // SetItems keeps the last value for a key that occurs twice.
    public static ImmutableDictionary<string, int> Lengths(ImmutableArray<string> names)
        => ImmutableDictionary<string, int>.Empty.SetItems(names.Select(static name => KeyValuePair.Create(name, name.Length)));

    public static ImmutableArray<int> Without(ImmutableArray<int> values, int index)
        => index >= 0 && index < values.Length ? values.RemoveAt(index) : values;

    public static ImmutableDictionary<string, int> Register(ImmutableDictionary<string, int> prices, string name)
        => prices.SetItem(name, 1);
}
