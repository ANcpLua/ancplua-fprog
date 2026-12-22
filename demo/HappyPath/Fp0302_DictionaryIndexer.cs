using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using Fprog;

namespace Demo.Fp0302_DictionaryIndexer;

// Correct: every lookup returns None for a missing key, which the caller tells apart from a price.
[Fprog.FunctionalCore]
public static class Prices
{
    public static Option<decimal> FromImmutable(ImmutableDictionary<string, decimal> prices, string sku)
        => prices.TryGetValue(sku, out var price) ? new Some<decimal>(price) : new None();

    public static Option<decimal> FromFrozen(FrozenDictionary<string, decimal> prices, string sku)
        => prices.TryGetValue(sku, out var price) ? new Some<decimal>(price) : new None();

    public static Option<decimal> FromSorted(ImmutableSortedDictionary<string, decimal> prices, string sku)
        => prices.TryGetValue(sku, out var price) ? new Some<decimal>(price) : new None();

    public static Option<decimal> FromKeyed(KeyedCollection<string, decimal> prices, string sku)
        => prices.TryGetValue(sku, out var price) ? new Some<decimal>(price) : new None();

    public static Option<decimal> FromInterface(IReadOnlyDictionary<string, decimal> prices, string sku)
        => prices.TryGetValue(sku, out var price) ? new Some<decimal>(price) : new None();
}
