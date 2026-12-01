using System;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0101_VoidDelegates;

// Correct: each delegate returns what it computes, and the caller gets one result per item.
[Fprog.FunctionalCore]
public static class Feedback
{
    public static ImmutableArray<TResult> Each<TResult>(ImmutableArray<int> items, Func<int, TResult> sink)
        => [.. items.Select(sink)];

    public static Func<string, string> Describe() => static line => line;
}
