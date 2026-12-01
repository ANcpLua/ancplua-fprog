using System.Collections.Immutable;

namespace Demo.Fp0203_MutableStaticCollection;

// Immutable collections in readonly fields: no code can change what the core reads.
[Fprog.FunctionalCore]
public static class Registry
{
    // C0
    public static readonly ImmutableArray<int> Shared = [];

    // E2
    public static readonly ImmutableDictionary<string, int> Prices = ImmutableDictionary<string, int>.Empty;

    // C8
    public static int SharedCount() => Shared.Length;

    // E3
    public static int Price(string name) => Prices.TryGetValue(name, out var price) ? price : 0;
}
