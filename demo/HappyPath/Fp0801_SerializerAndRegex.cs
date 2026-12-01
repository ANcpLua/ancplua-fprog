using System;

namespace Demo.Fp0801_SerializerAndRegex;

[Fprog.FunctionalCore]
public sealed record Order(string Id);

// The shell deserializes the order and runs the pattern; the core takes the order and the match, and compares the
// letter ordinally.
[Fprog.FunctionalCore]
public static class Boundary
{
    public static Order Read(Order? order) => order ?? new Order("");

    public static bool Matches(bool matched) => matched;

    public static bool HasLetter(string input, string letter) => input.Contains(letter, StringComparison.OrdinalIgnoreCase);
}
