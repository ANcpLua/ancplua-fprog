using System;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0107_PointersInCore;

// Correct: no pointer and no unsafe code. A function returns the new value or a new array instead of writing into
// memory the caller owns, and a span stands for the missing pointer.
[Fprog.FunctionalCore]
public static class Cells
{
    public static int Overwrite() => 42;

    public static ImmutableArray<int> SetFirst(int[] values) => values.Length == 0 ? [] : [7, .. values.Skip(1)];

    public static int Copy(int value) => value;

    public static bool IsEmpty()
    {
        ReadOnlySpan<int> missing = default;
        return missing.IsEmpty;
    }
}
