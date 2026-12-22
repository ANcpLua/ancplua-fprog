using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Demo.Fp0104_ConstructorKeepsParameter;

// Correct: the constructor sorts a copy of its own and leaves the caller's scores as they were.
[Fprog.FunctionalCore]
public sealed class Ranking
{
    private readonly ImmutableArray<int> _scores;

    public Ranking(IEnumerable<int> scores)
    {
        var sorted = scores.ToList();
        sorted.Sort(static (left, right) => left.CompareTo(right));
        _scores = [.. sorted];
    }

    public int Best => _scores.Length > 0 ? _scores[^1] : 0;
}

// Correct: List<T> copies the caller's items, so clearing the copy leaves the caller's list as it was.
[Fprog.FunctionalCore]
public static class Reset
{
    public static int Emptied(IList<int> items)
    {
        var copy = new List<int>(items);
        copy.Clear();
        return copy.Count;
    }
}
