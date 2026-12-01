using System.Collections.Immutable;

namespace Demo.Fp0203_MutableCollectionInClass;

// E1: an ImmutableArray is the caller's no longer; nobody can change it.
[Fprog.FunctionalCore]
public sealed class Cart(ImmutableArray<int> items)
{
    public ImmutableArray<int> Items { get; } = items;
    public int Count => Items.Length;
}
