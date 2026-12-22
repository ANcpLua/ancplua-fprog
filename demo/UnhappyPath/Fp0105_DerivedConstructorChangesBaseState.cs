using System.Collections.Generic;

namespace Demo.Fp0105_DerivedConstructorChangesBaseState;

// Bug: the base keeps the caller's list, and the derived constructor clears it after the base constructor returned.
// new Archived(lines) empties the caller's list; a caller that tested lines.Count before reads an element that is gone.
[Fprog.FunctionalCore]
public closed class Order
{
    protected readonly List<int> Lines; // expect: FP0203

    protected Order(List<int> lines) => Lines = lines;

    public int Count => Lines.Count;
}

[Fprog.FunctionalCore]
public sealed class Archived : Order
{
    public Archived(List<int> lines) : base(lines) => Lines.Clear(); // expect: FP0105
}
