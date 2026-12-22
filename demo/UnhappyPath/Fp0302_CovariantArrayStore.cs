using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0302_CovariantArrayStore;

// Bug: the cells are the string[] that ToArray returns, seen as object[]. An array keeps the element type it was
// created with, so storing the count throws ArrayTypeMismatchException although the index is in range.
[Fprog.FunctionalCore]
public static class Rows
{
    public static ImmutableArray<object> WithCount(ImmutableArray<string> names, int count)
    {
        object[] cells = names.ToArray();
        if (cells.Length > 0)
            cells[0] = count; // expect: FP0302

        return [.. cells];
    }
}
