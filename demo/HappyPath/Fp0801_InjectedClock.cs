using System;

namespace Demo.Fp0801_InjectedClock;

// Correct: the shell reads the clock and passes the time in. The timestamp and the dice roll are read in the shell
// as well, which keeps them out of the core.
[Fprog.FunctionalCore]
public static class Deadline
{
    public static bool IsLate(DateTimeOffset due, DateTimeOffset now) => now > due;
}
