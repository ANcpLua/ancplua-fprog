using System.Collections.Generic;

namespace Demo.Fp0105_CollectionSubclassChangesItself;

// Correct: Empty returns a new, empty basket and leaves this one as it was.
[Fprog.FunctionalCore]
public sealed class Basket : List<int>
{
    public Basket(IEnumerable<int> items) : base(items)
    {
    }

    public Basket Empty() => new([]);
}
