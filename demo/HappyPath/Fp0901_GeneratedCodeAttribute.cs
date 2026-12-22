using Fprog;

namespace Demo.Fp0901_GeneratedCodeAttribute;

[Fprog.FunctionalCore]
public static class Shares
{
    // The code changed as FP0302 said, so no mark is needed. A file that a tool writes is marked with
    // generated_code = true in .editorconfig instead.
    public static Option<int> Each(int total, int people) => people != 0 ? new Some<int>(total / people) : new None();
}
