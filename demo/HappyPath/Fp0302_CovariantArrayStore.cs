using System.Collections.Immutable;

namespace Demo.Fp0302_CovariantArrayStore;

// Correct: the collection expression creates an object[], which takes the count as it takes the names.
[Fprog.FunctionalCore]
public static class Rows
{
    public static ImmutableArray<object> WithCount(ImmutableArray<string> names, int count)
    {
        object[] cells = [.. names];
        if (cells.Length > 0)
            cells[0] = count;

        return [.. cells];
    }
}
