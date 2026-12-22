using System;

namespace Demo.Fp0107_PointersInCore;

// Correct: no pointer and no unsafe code. ReadOnlySpan<T> reads the elements without pinning or raw pointers.
[Fprog.FunctionalCore]
public static class Cells
{
    public static int Sum(int[] values)
    {
        ReadOnlySpan<int> span = values;
        var total = 0;
        foreach (var value in span)
            total += value;
        return total;
    }

    public static int Copy(int value) => value;

    public static bool IsEmpty(int[] values)
    {
        ReadOnlySpan<int> span = values;
        return span.IsEmpty;
    }
}
