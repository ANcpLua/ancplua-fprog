using System.Collections.Generic;
using System.Collections.Immutable;

namespace Demo.Fp0203_MutableCollectionInClass;

// E1: the cart holds an immutable copy, so a change to the caller's list after construction does not reach it.
[Fprog.FunctionalCore]
public sealed class Cart(List<int> items)
{
    public ImmutableList<int> Items { get; } = [.. items];
    public ImmutableList<int> View => Items;
}
