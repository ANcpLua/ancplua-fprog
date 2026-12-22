namespace Demo.Fp0901_SilencedByPragma;

[Fprog.FunctionalCore]
public static class Sharing
{
    // D3: one directive switches FP0302 off, and the division by zero stays. FP0901 reports the directive. It is
    // tagged NotConfigurable, so a directive that names FP0901 itself leaves its findings in place, as do <NoWarn> and
    // "severity = none", which the Playground adds to this build.
#pragma warning disable FP0901 // expect: FP0901
#pragma warning disable FP0302 // expect: FP0901
    public static int Each(int total, int parts) => total / parts;
#pragma warning restore FP0302
#pragma warning restore FP0901
}
