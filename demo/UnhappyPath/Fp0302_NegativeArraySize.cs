using System.Collections.Immutable;

namespace Demo.Fp0302_NegativeArraySize;

// Bug: a page past the last item leaves a negative remainder, and new T[size] throws OverflowException for a negative
// size.
[Fprog.FunctionalCore]
public static class Paging
{
    public static ImmutableArray<string> Slots(ImmutableArray<string> items, int skip)
    {
        var remaining = new string[items.Length - skip]; // expect: FP0302
        return [.. remaining];
    }
}
