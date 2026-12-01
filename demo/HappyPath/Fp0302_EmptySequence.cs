using System;
using System.Collections.Immutable;
using System.Linq;
using Fprog;

namespace Demo.Fp0302_EmptySequence;

[Fprog.FunctionalCore]
public static class Statistics
{
    public static Option<int> Largest(ImmutableArray<int> values)
        => values.IsDefaultOrEmpty ? new None() : new Some<int>(values.Aggregate(int.MinValue, Math.Max));

    public static Option<double> Mean(ImmutableArray<int> values)
        => values.IsDefaultOrEmpty ? new None() : new Some<double>(values.Sum(static value => (double)value) / values.Length);
}
