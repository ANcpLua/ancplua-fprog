using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0104_AliasOfParameter;

[Fprog.FunctionalCore]
public sealed record Line
{
    public int Quantity { get; init; }
}

[Fprog.FunctionalCore]
public sealed record Order
{
    public int Total { get; init; }
    public Line? First { get; init; }
    public ImmutableList<Line> Lines { get; init; } = [];
}

// Correct: each function returns a changed copy; the caller's order stays as it was.
[Fprog.FunctionalCore]
public static class Normalizer
{
    public static Order ViaLocal(Order order) => order with { Total = 0 };

    public static Order ViaMember(Order order)
        => order.First is { } first ? order with { First = first with { Quantity = first.Quantity + 1 } } : order;

    public static Order ViaForeach(Order order)
        => order with { Lines = [.. order.Lines.Select(static line => line with { Quantity = 0 })] };

    public static Order ViaPattern(Order order) => order with { Total = 1 };
}
