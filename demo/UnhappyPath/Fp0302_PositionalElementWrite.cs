using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Fprog;

namespace Demo.Fp0302_PositionalElementWrite;

// Bug: both members write the first element of an array that can be empty. The index is checked before the value
// is assigned and before the call that takes the element as an out argument runs.
[Fprog.FunctionalCore]
public static class Slots
{
    // P1: for an empty array the assignment throws IndexOutOfRangeException.
    public static ImmutableArray<int> WithFirst(ImmutableArray<int> values, int value)
    {
        var slots = values.ToArray();
        slots[0] = value; // expect: FP0302
        return [.. slots];
    }

    // P2: the element as an out argument throws in the same way before TryParse runs.
    public static Option<ImmutableArray<int>> ParseFirst(ImmutableArray<int> values, string text)
    {
        var slots = values.ToArray();
        return int.TryParse(text, CultureInfo.InvariantCulture, out slots[0]) // expect: FP0302
            ? new Some<ImmutableArray<int>>([.. slots])
            : new None();
    }
}
