using System.Collections.Immutable;

namespace Demo.Fp0105_CollectionSubclassChangesItself;

// Correct: Empty returns a new, empty basket and leaves this one as it was.
[Fprog.FunctionalCore]
public sealed class Basket(ImmutableList<int> items)
{
    public ImmutableList<int> Items { get; } = items;

    public Basket Empty() => new(ImmutableList<int>.Empty);
}
