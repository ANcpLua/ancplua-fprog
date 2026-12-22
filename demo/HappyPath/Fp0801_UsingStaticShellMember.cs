namespace Demo.Fp0801_UsingStaticShellMember;

// Correct: the shell writes the log and reads the file; the core gets the text as a value.
[Fprog.FunctionalCore]
public static class Report
{
    public static decimal Net(decimal gross) => gross / 1.2m;

    public static int Length(string text) => text.Length;
}
