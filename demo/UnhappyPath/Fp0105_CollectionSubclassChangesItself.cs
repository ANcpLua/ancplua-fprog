using System.Collections.Generic;

namespace Demo.Fp0105_CollectionSubclassChangesItself;

// Bug: the basket is a list, and Empty changes that list. A caller that tested Count before it called Empty reads
// an element that is gone: basket[0] throws ArgumentOutOfRangeException.
[Fprog.FunctionalCore]
public sealed class Basket : List<int>
{
    public Basket(IEnumerable<int> items) : base(items)
    {
    }

    public int Empty()
    {
        Clear(); // expect: FP0105
        return Count;
    }
}
