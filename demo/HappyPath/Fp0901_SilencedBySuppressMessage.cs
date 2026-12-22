using Fprog;

namespace Demo.Fp0901_SilencedBySuppressMessage;

[Fprog.FunctionalCore]
public static class Checks
{
    // The code changed as FP0301 said, so no attribute is needed. A rule the owner wants off goes into .editorconfig.
    public static Result<int, string> Positive(int value)
        => value > 0 ? new Ok<int>(value) : new Error<string>("value must be positive");
}
