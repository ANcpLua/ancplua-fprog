using System.Collections.Generic;

namespace Demo.Fp0104_StructConstructorTakesOverParameter;

// Correct: the new cart starts from a copy of other's items, so the extra item stays in the new cart.
[Fprog.FunctionalCore]
public struct Cart
{
    public readonly List<int> Items;

    public Cart(List<int> items) => Items = items;

    public Cart(Cart other, int extra)
    {
        this = new Cart([.. other.Items]);
        Items.Add(extra);
    }
}
