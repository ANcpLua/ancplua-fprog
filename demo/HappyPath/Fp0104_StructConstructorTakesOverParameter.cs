using System.Collections.Immutable;

namespace Demo.Fp0104_StructConstructorTakesOverParameter;

// Correct: the new cart holds other's items and the extra one; the cart the caller passed in keeps its own items.
[Fprog.FunctionalCore]
public struct Cart
{
    public readonly ImmutableArray<int> Items;

    public Cart(ImmutableArray<int> items) => Items = items;

    public Cart(Cart other, int extra)
    {
        this = new Cart(other.Items.Add(extra));
    }
}
