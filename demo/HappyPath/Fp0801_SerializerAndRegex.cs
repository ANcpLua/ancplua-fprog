using System;

namespace Demo.Fp0801_SerializerAndRegex;

[Fprog.FunctionalCore]
public sealed record Order(string Id);

// The shell deserializes and matches; the core takes the order and compares text ordinally.
[Fprog.FunctionalCore]
public static class Boundary
{
    public static string Read(Order order) => order.Id;

    public static bool Matches(bool matched) => matched;

    public static bool HasLetter(string input, string letter) => input.Contains(letter, StringComparison.OrdinalIgnoreCase);
}
