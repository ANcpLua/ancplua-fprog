namespace Demo.Fp0105_FieldKeywordInGetter;

// Correct: Visit returns a new counter; reading Visits changes nothing.
[Fprog.FunctionalCore]
public sealed class Counter(int visits)
{
    public int Visits { get; } = visits;

    public Counter Visit() => new(Visits + 1);
}
