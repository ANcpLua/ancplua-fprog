using System.Collections.Generic;

namespace Demo.Fp0104_CallHandsBackParameter;

// Bug: each call hands back storage the caller owns. Window returns a view of the caller's set, Pick returns the
// caller's list, and the pair holds the caller's list. Clearing what they hand back empties the caller's data.
[Fprog.FunctionalCore]
public static class Scores
{
    public static int Trim(SortedSet<int> scores)
    {
        Window(scores).Clear(); // expect: FP0104
        return scores.Count;
    }

    public static int Reset(List<int> scores)
    {
        Pick(scores).Clear(); // expect: FP0104
        return scores.Count;
    }

    public static int Drop(List<int> scores)
    {
        var named = KeyValuePair.Create("scores", scores);
        named.Value.Clear(); // expect: FP0104
        return scores.Count;
    }

    private static SortedSet<int> Window(SortedSet<int> scores) => scores.GetViewBetween(0, 10); // expect: FP0302

    private static List<int> Pick(List<int> scores) => scores;
}
