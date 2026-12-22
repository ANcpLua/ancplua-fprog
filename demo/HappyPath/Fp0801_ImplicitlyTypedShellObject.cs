namespace Demo.Fp0801_ImplicitlyTypedShellObject;

// Correct: the shell opens the file and calls the network; the core gets the line the shell read.
[Fprog.FunctionalCore]
public static class Importer
{
    public static string FirstLine(string? line) => line ?? "";
}
