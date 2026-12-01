using Fprog;

namespace Demo.Fp0301_DoesNotReturn;

[Fprog.FunctionalCore]
public static class Validation
{
    public static Result<int, string> Positive(int value)
        => value > 0 ? new Ok<int>(value) : new Error<string>("value must be positive");
}
