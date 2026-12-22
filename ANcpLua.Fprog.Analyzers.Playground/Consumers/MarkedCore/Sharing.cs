namespace MarkedCore;

// The attribute is the opt-in: a finding in a marked type is an error by default, so `dotnet build` fails with no
// .editorconfig and no TreatWarningsAsErrors.
[Fprog.FunctionalCore]
public static class Sharing
{
    public static int Each(int total, int parts) => total / parts; // expect: FP0302
}
