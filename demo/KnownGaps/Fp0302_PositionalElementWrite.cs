using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

namespace Demo.Fp0302_PositionalElementWrite;

[Fprog.FunctionalCore]
public static class Slots
{
    // P1: for an empty array the assignment throws IndexOutOfRangeException. FP0302 reports the same index when it
    // reads, as in `return slots[0];`, and not when it writes.
    public static ImmutableArray<int> WithFirst(ImmutableArray<int> values, int value)
    {
        var slots = values.ToArray();
        slots[0] = value;
        return [.. slots];
    }

    // P2: the element as an out argument throws in the same way before TryParse runs.
    public static ImmutableArray<int> ParseFirst(ImmutableArray<int> values, string text)
    {
        var slots = values.ToArray();
        return int.TryParse(text, CultureInfo.InvariantCulture, out slots[0]) ? [.. slots] : values;
    }
}
