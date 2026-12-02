using System.Collections.Immutable;

namespace Demo.Fp0104_ConvertedBranches;

// Correct: the chosen scores come back as a new array alongside its kind; the caller's collections stay as they were.
[Fprog.FunctionalCore]
public static class Scores
{
    public static (ImmutableArray<int> Values, int Kind) Reset(
        ImmutableArray<int> fixedScores, ImmutableArray<int> openScores, bool useFixed)
    {
        var (values, kind) = useFixed ? (fixedScores, 0) : (openScores, 1);
        return (values.IsEmpty ? values : values.SetItem(0, 0), kind);
    }
}
