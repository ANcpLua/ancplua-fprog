using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Fprog;

namespace Demo.Fp0104_OutArgument;

[Fprog.FunctionalCore]
public sealed record Counter
{
    public int Value { get; init; }
    public ImmutableArray<int> History { get; init; } = [0, 0, 0, 0];
}

// Correct: the parsed value is a local, and the new state is returned; a text that is no number gives None.
[Fprog.FunctionalCore]
public static class Reader
{
    public static Option<Counter> Read(string text, Counter counter)
        => int.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? new Some<Counter>(counter with { Value = value })
            : new None();

    public static Option<ImmutableArray<int>> ReadInto(string text, int[] slots)
        => slots.Length > 0 && int.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? new Some<ImmutableArray<int>>([value, .. slots.Skip(1)])
            : new None();

    public static Counter Bump(Counter counter)
        => counter.History.Length > 0
            ? counter with { History = counter.History.SetItem(0, counter.History[0] + 1) }
            : counter;
}
