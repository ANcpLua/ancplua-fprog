using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Demo.Fp0104_ConstructorKeepsParameter;

// Bug: the constructor keeps the caller's list and sorts it. After new Ranking(scores), the caller finds its scores
// in another order.
[Fprog.FunctionalCore]
public sealed class Ranking
{
    private readonly List<int> _scores; // expect: FP0203

    public Ranking(List<int> scores)
    {
        _scores = scores;
        _scores.Sort(); // expect: FP0104
    }

    public int Best => _scores.Count > 0 ? _scores[^1] : 0;
}

// Bug: Collection<T> wraps the caller's list, so clearing the wrapper empties the caller's list.
[Fprog.FunctionalCore]
public static class Reset
{
    public static int Emptied(IList<int> items)
    {
        var view = new Collection<int>(items);
        view.Clear(); // expect: FP0104, FP0302
        return view.Count;
    }
}
