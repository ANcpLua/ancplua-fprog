using System.Collections.Immutable;

namespace Demo.Fp0302_PartialCollectionMembers;

[Fprog.FunctionalCore]
public static class Catalog
{
    // B5: ToImmutableDictionary throws only for a key that comes with another value; name => name.Length is now silent
    // through samevalue(...), while mapping (Name, Price) pairs still reports because repeated names can hold different
    // prices (measured 2026-12-04, docs/EVAL.md, "Ten pairs").
    public static ImmutableDictionary<string, int> Lengths(ImmutableArray<string> names)
        => names.ToImmutableDictionary(static name => name, static name => name.Length);

    // B6: ArgumentOutOfRangeException when index lies outside the array. The reference docs name no exception.
    public static ImmutableArray<int> Without(ImmutableArray<int> values, int index) => values.RemoveAt(index); // expect: FP0302

    // B7: ArgumentException when the key is there with another value.
    public static ImmutableDictionary<string, int> Register(ImmutableDictionary<string, int> prices, string name)
        => prices.Add(name, 1); // expect: FP0302
}
