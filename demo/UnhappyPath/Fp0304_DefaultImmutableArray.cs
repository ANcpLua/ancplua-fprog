using System.Collections.Immutable;

namespace Demo.Fp0304_DefaultImmutableArray;

[Fprog.FunctionalCore]
public sealed record Order(string Id, ImmutableArray<decimal> Lines);

[Fprog.FunctionalCore]
public static class Orders
{
    // B17: default(ImmutableArray<T>) wraps a null array.
    public static Order Empty() => new Order("none", default); // expect: FP0304

    // B16: NullReferenceException for the order above.
    public static int Count(Order order) => order.Lines.Length;

    // B16: the list pattern reads Length and throws the same.
    public static decimal First(Order order) => order.Lines is [var first, ..] ? first : 0m;

    // B17 in its other forms.
    public static Order Typed() => new Order("none", default(ImmutableArray<decimal>)); // expect: FP0304
    public static Order Constructed() => new Order("none", new ImmutableArray<decimal>()); // expect: FP0304
    public static Order TargetTyped() => new Order("none", new()); // expect: FP0304
    public static Order Defaulted(ImmutableArray<decimal> lines = default) => new Order("none", lines); // expect: FP0304
}
