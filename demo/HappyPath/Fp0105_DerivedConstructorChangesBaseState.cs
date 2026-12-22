using System.Collections.Immutable;

namespace Demo.Fp0105_DerivedConstructorChangesBaseState;

// Correct: the derived constructor hands the base the lines it wants it to keep.
[Fprog.FunctionalCore]
public closed class Order
{
    protected readonly ImmutableList<int> Lines;

    protected Order(ImmutableList<int> lines) => Lines = lines;

    public int Count => Lines.Count;
}

[Fprog.FunctionalCore]
public sealed class Archived : Order
{
    public Archived() : base(ImmutableList<int>.Empty)
    {
    }
}
