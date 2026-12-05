using System.Collections.Generic;
using System.Collections.Immutable;

namespace Demo.Fp0302_ChangeInTheRightSideOfAWrite;

// Correct: the marker is removed before the size test, so the test sees the size that the write meets.
[Fprog.FunctionalCore]
public static class Markers
{
    public static ImmutableArray<int> Flagged(ImmutableArray<int> values, int marker)
    {
        var list = new List<int>(values);
        var removed = list.Remove(marker);
        if (list.Count > 0)
            list[0] = removed ? -1 : 0;

        return [.. list];
    }
}
