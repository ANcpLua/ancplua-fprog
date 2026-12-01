using Fprog;

namespace Demo.Fp0901_SilencedByPragma;

[Fprog.FunctionalCore]
public static class Sharing
{
    // The code changed as FP0302 said, so no directive is needed. A rule the owner wants off goes into .editorconfig.
    public static Option<int> Each(int total, int parts) => parts != 0 ? new Some<int>(total / parts) : new None();
}
