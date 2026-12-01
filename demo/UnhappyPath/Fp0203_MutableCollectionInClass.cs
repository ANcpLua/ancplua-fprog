using System.Collections.Generic;

namespace Demo.Fp0203_MutableCollectionInClass;

// E1: the caller keeps the list it passed in and can change it afterwards.
[Fprog.FunctionalCore]
public sealed class Cart(List<int> items)
{
    public List<int> Items { get; } = items; // expect: FP0203
    public IReadOnlyList<int> View => Items; // expect: FP0203
}
