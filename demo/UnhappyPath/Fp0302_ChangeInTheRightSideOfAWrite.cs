using System.Collections.Generic;
using System.Collections.Immutable;

namespace Demo.Fp0302_ChangeInTheRightSideOfAWrite;

// Bug: the setter checks the index after the right side has run, and the right side removes the marker. A list that
// held only the marker is empty by then, so the write throws ArgumentOutOfRangeException although the test passed.
[Fprog.FunctionalCore]
public static class Markers
{
    public static ImmutableArray<int> Flagged(ImmutableArray<int> values, int marker)
    {
        var list = new List<int>(values);
        if (list.Count > 0)
            list[0] = list.Remove(marker) ? -1 : 0; // expect: FP0302

        return [.. list];
    }
}
