using System.Collections.Immutable;

namespace Demo.Fp0304_DefaultImmutableArray;

[Fprog.FunctionalCore]
public sealed record Order(string Id, ImmutableArray<decimal> Lines);

[Fprog.FunctionalCore]
public static class Orders
{
    // B17: an empty array holds no lines, and Length and list patterns work on it.
    public static Order Empty() => new Order("none", []);

    // B16
    public static int Count(Order order) => order.Lines.Length;

    // B16
    public static decimal First(Order order) => order.Lines is [var first, ..] ? first : 0m;

    // B17 in its other forms.
    public static Order Typed() => new Order("none", ImmutableArray<decimal>.Empty);
    public static Order Constructed() => new Order("none", ImmutableArray<decimal>.Empty);
    public static Order TargetTyped() => new Order("none", []);

    // A value from the caller can still hold the default; IsDefault tells it apart.
    public static Order Defaulted(ImmutableArray<decimal> lines) => new Order("none", lines.IsDefault ? [] : lines);
}
