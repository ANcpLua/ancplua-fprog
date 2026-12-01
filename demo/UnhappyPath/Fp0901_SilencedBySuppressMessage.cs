using System;
using System.Diagnostics.CodeAnalysis;

namespace Demo.Fp0901_SilencedBySuppressMessage;

[Fprog.FunctionalCore]
public static class Checks
{
    // D4: one attribute switches FP0301 off, and the throw stays. A finding inside the method would be suppressed by
    // the attribute it reports, so FP0901 reports it without a location and names this file and line in its message.
    [SuppressMessage("Functional", "FP0301")] // expect without location: FP0901
    public static int Positive(int value) => value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
}
