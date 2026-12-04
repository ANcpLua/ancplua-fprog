using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Fprog;

namespace Demo.Fp0302_PositionalElementWrite;

// Correct: each member tests that the array has a first element before it writes it, and an empty input gives None.
[Fprog.FunctionalCore]
public static class Slots
{
    // P1: the early return leaves only arrays with a first element for the assignment.
    public static Option<ImmutableArray<int>> WithFirst(ImmutableArray<int> values, int value)
    {
        var slots = values.ToArray();
        if (slots.Length == 0)
            return new None();

        slots[0] = value;
        return new Some<ImmutableArray<int>>([.. slots]);
    }

    // P2: the length test comes before the element is taken as an out argument.
    public static Option<ImmutableArray<int>> ParseFirst(ImmutableArray<int> values, string text)
    {
        var slots = values.ToArray();
        return slots.Length > 0 && int.TryParse(text, CultureInfo.InvariantCulture, out slots[0])
            ? new Some<ImmutableArray<int>>([.. slots])
            : new None();
    }
}
