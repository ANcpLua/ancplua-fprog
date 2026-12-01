using Fprog;

namespace Demo.Fp0301_ThrowHelper;

// Correct: a failed check is a value that the caller has to look at.
[Fprog.FunctionalCore]
public static class Guard
{
    public static Result<int, string> Positive(int value)
        => value > 0 ? new Ok<int>(value) : new Error<string>("value must be positive");

    public static Result<string, string> Named(string? name)
        => name is null ? new Error<string>("name is missing")
            : string.IsNullOrWhiteSpace(name) ? new Error<string>("name is empty or white space")
            : new Ok<string>(name);

    public static Result<int, string> Keyword(int value)
        => value > 0 ? new Ok<int>(value) : new Error<string>("value must be positive");
}
