using System.Collections.Immutable;

namespace Demo.Fp0304_DefaultImmutableArray;

[Fprog.FunctionalCore]
public sealed record Order(string Id, ImmutableArray<decimal> Lines);

[Fprog.FunctionalCore]
public static class Orders
{
    // B17: an empty array holds no lines, and Length and list patterns work on it.
    public static Order Empty() => new Order("none", []);
    public static Order Typed() => new Order("none", ImmutableArray<decimal>.Empty);

    // B16
    public static int Count(Order order) => order.Lines.Length;

    // A value from the shell can still hold the default; IsDefault tells it apart.
    public static Order FromShell(string id, ImmutableArray<decimal> lines) => new Order(id, lines.IsDefault ? [] : lines);
}
