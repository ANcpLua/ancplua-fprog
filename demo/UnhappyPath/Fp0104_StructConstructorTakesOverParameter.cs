using System.Collections.Generic;

namespace Demo.Fp0104_StructConstructorTakesOverParameter;

// Bug: this = other makes the new cart share other's list, so the extra item lands in the cart the caller passed in.
[Fprog.FunctionalCore]
public struct Cart
{
    public readonly List<int> Items; // expect: FP0203

    public Cart(List<int> items) => Items = items;

    public Cart(Cart other, int extra)
    {
        this = other;
        Items.Add(extra); // expect: FP0104
    }
}
