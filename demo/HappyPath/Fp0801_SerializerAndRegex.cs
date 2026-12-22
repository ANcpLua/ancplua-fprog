using System;

namespace Demo.Fp0801_SerializerAndRegex;

[Fprog.FunctionalCore]
public sealed record Order(string Id);

// The shell deserializes the order; the core takes the order, compares the code and the letter ordinally and checks
// the four digits with a list pattern.
[Fprog.FunctionalCore]
public static class Boundary
{
    public static Order Read(Order? order) => order ?? new Order("");

    public static bool HasCode(string text, string code)
        => text.Length == code.Length + 5
           && text.StartsWith(code + "-", StringComparison.Ordinal)
           && text is [.., >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9'];

    public static bool HasLetter(string input, string letter) => input.Contains(letter, StringComparison.OrdinalIgnoreCase);
}
