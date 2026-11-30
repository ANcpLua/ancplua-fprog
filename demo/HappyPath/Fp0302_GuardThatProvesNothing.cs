using System.Collections.Immutable;

namespace Demo.Fp0302_GuardThatProvesNothing;

// Correct: each test keeps every failing value away from the operation, and the result says whether there is a
// value at all.
[Fprog.FunctionalCore]
public static class Guards
{
    public sealed record Found(int Value);
    public sealed record Missing;
    public union Lookup(Found, Missing);

    // A1: divides on the branch where the divisor is not zero.
    public static Lookup Share(int amount, int parts) => parts == 0 ? new Missing() : new Found(amount / parts);

    // A2: the early return leaves only nonzero divisors for the division.
    public static Lookup ShareAfterTest(int amount, int parts)
    {
        if (parts == 0)
            return new Missing();

        return new Found(amount / parts);
    }

    // A3: reads only an index inside the array.
    public static Lookup ElementAt(ImmutableArray<int> values, int index)
        => !values.IsDefault && index >= 0 && index < values.Length ? new Found(values[index]) : new Missing();

    // A4: reads the first element only when there is one.
    public static Lookup First(ImmutableArray<int> values) => values.IsDefaultOrEmpty ? new Missing() : new Found(values[0]);

    // A5: tests the index it reads.
    public static Lookup ElementAtTestedIndex(ImmutableArray<int> values, int index)
        => !values.IsDefault && 0 <= index && index < values.Length ? new Found(values[index]) : new Missing();
}
