using System.Collections.Immutable;

namespace Demo.Fp0105_FieldBehindAlias;

[Fprog.FunctionalCore]
public sealed class Scores
{
    private readonly ImmutableDictionary<int, int> _scores;
    private readonly ImmutableDictionary<int, int> _initial;

    public Scores()
        : this(ImmutableDictionary<int, int>.Empty, ImmutableDictionary<int, int>.Empty)
    {
    }

    private Scores(ImmutableDictionary<int, int> scores, ImmutableDictionary<int, int> initial)
    {
        _scores = scores;
        _initial = initial;
    }

    public int Count => _scores.Count;

    public Scores Remember(int player, int score)
        => new(_scores.SetItem(player, score), _initial.ContainsKey(player) ? _initial : _initial.SetItem(player, score));
}
