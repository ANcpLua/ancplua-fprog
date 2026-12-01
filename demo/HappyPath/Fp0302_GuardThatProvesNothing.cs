using System.Collections.Immutable;
using Fprog;

namespace Demo.Fp0302_GuardThatProvesNothing;

// Correct: each test keeps every failing value away from the operation, and the result says whether there is a
// value at all.
[Fprog.FunctionalCore]
public static class Guards
{
    // A1: divides on the branch where the divisor is not zero.
    public static Option<int> WrongBranch(int amount, int parts) => parts == 0 ? new None() : new Some<int>(amount / parts);

    // A2: the early return leaves only nonzero divisors for the division.
    public static Option<int> EmptyTest(int amount, int parts)
    {
        if (parts == 0)
            return new None();

        return new Some<int>(amount / parts);
    }

    // A3: reads only an index inside the array.
    public static Option<int> WrongIndexBranch(ImmutableArray<int> values, int index)
        => !values.IsDefault && index >= 0 && index < values.Length ? new Some<int>(values[index]) : new None();

    // A4: reads the first element only when there is one.
    public static Option<int> WrongEmptyBranch(ImmutableArray<int> values)
        => values.IsDefaultOrEmpty ? new None() : new Some<int>(values[0]);

    // A5: tests the index it reads, too.
    public static Option<int> OtherIndex(ImmutableArray<int> values, int checkedIndex, int usedIndex)
        => !values.IsDefault && checkedIndex < values.Length && 0 <= usedIndex && usedIndex < values.Length
            ? new Some<int>(values[usedIndex])
            : new None();
}
