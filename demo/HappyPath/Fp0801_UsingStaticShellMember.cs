using static System.Math;

namespace Demo.Fp0801_UsingStaticShellMember;

// Correct: the shell writes the log and reads the file; the core gets the text as a value. A static import of pure
// functions is fine.
[Fprog.FunctionalCore]
public static class Report
{
    public static decimal Net(decimal gross) => gross / 1.2m;

    public static int Length(string text) => text.Length;

    internal static double Diagonal(double a, double b) => Sqrt(a * a + b * b);
}
