using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0801_ConcurrencyPrimitives;

// Correct: the core maps the values in order. The lock, the ambient value and the thread pool stay in the shell,
// which hands the core the values it read.
[Fprog.FunctionalCore]
public static class Compute
{
    public static ImmutableArray<int> Unordered(ImmutableArray<int> values)
        => [.. values.Select(value => value * 2)];
}
