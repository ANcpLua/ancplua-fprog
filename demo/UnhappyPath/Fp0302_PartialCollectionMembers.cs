using System.Collections.Immutable;

namespace Demo.Fp0302_PartialCollectionMembers;

[Fprog.FunctionalCore]
public static class Catalog
{
    // B5: FP0302 reports this call, but it does not throw: ToImmutableDictionary throws only for a key that comes with
    // another value, and name.Length is one value per name (measured 2026-12-04, docs/EVAL.md, "Ten pairs").
    public static ImmutableDictionary<string, int> Lengths(ImmutableArray<string> names)
        => names.ToImmutableDictionary(static name => name, static name => name.Length); // expect: FP0302

    // B6: ArgumentOutOfRangeException when index lies outside the array. The reference docs name no exception.
    public static ImmutableArray<int> Without(ImmutableArray<int> values, int index) => values.RemoveAt(index); // expect: FP0302

    // B7: ArgumentException when the key is there with another value.
    public static ImmutableDictionary<string, int> Register(ImmutableDictionary<string, int> prices, string name)
        => prices.Add(name, 1); // expect: FP0302
}
