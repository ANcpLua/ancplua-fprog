using System.Collections.Generic;
using System.Collections.Immutable;

namespace Demo.Fp0105_NamedTupleSlot;

[Fprog.FunctionalCore]
public sealed class Scores
{
    private readonly ImmutableArray<int> _scores = [];

    public int ScoreWithBonus(int bonus)
    {
        var round = (Items: new List<int>(_scores), Bonus: bonus);
        ref var items = ref round.Items;
        round.Item1.Add(round.Bonus);
        return items.Count;
    }
}
