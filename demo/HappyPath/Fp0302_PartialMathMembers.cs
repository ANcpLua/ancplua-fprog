using System;

namespace Demo.Fp0302_PartialMathMembers;

// The tests before each call rule out the failing arguments: low <= high for Clamp, parts != 0 for DivRem.
[Fprog.FunctionalCore]
public static class Bounds
{
    public static int Limit(int value, int low, int high) => low <= high ? Math.Clamp(value, low, high) : value;

    public static int Percent(int value) => Math.Clamp(value, 0, 100);

    public static (int Quotient, int Remainder) Share(int total, int parts) => parts != 0 ? Math.DivRem(total, parts) : (0, total);
}
