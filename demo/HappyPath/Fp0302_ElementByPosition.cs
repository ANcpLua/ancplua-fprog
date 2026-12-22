using System.Collections.Immutable;
using Fprog;

namespace Demo.Fp0302_ElementByPosition;

[Fprog.FunctionalCore]
public static class Selection
{
    public static Option<int> Head(ImmutableArray<int> values)
        => values.IsDefaultOrEmpty ? new None() : new Some<int>(values[0]);
}
