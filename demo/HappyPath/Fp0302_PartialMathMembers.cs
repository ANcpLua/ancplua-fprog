using System;
using Fprog;

namespace Demo.Fp0302_PartialMathMembers;

// The tests before each call rule out the failing arguments: low <= high for Clamp, parts != 0 for DivRem.
[Fprog.FunctionalCore]
public static class Bounds
{
    public static Option<int> Limit(int value, int low, int high)
        => low <= high ? new Some<int>(Math.Clamp(value, low, high)) : new None();

    public static Option<(int Quotient, int Remainder)> Share(int total, int parts)
        => parts != 0 ? new Some<(int Quotient, int Remainder)>(Math.DivRem(total, parts)) : new None();
}
