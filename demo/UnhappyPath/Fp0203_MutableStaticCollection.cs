using System.Collections.Generic;

namespace Demo.Fp0203_MutableStaticCollection;

// The fields are readonly, but the collections they hold are not: any code outside the core can change what the
// core reads.
[Fprog.FunctionalCore]
public static class Registry
{
    // C0
    public static readonly List<int> Shared = new(); // expect: FP0203

    // E2
    public static readonly Dictionary<string, int> Prices = new(); // expect: FP0203

    // C8: reads C0, reported there.
    public static int SharedCount() => Shared.Count;

    // E3: reads E2, reported there.
    public static int Price(string name) => Prices.TryGetValue(name, out var price) ? price : 0;
}
