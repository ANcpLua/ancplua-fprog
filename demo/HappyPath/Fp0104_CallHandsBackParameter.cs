using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0104_CallHandsBackParameter;

// Correct: each method returns a new collection computed from the caller's data and leaves that data as it was.
[Fprog.FunctionalCore]
public static class Scores
{
    public static ImmutableSortedSet<int> Trim(SortedSet<int> scores) =>
        scores.Where(score => score is < 0 or > 10).ToImmutableSortedSet();

    public static ImmutableList<int> Reset(List<int> scores) => scores.Take(0).ToImmutableList();

    public static ImmutableList<int> Drop(List<int> scores)
    {
        var named = KeyValuePair.Create("scores", scores.ToImmutableList());
        return named.Value.Clear();
    }
}
