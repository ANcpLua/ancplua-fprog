namespace Demo.Fp0105_StructReplacesItself;

// Correct: Cleared returns a new meter and leaves this one as it was built.
[Fprog.FunctionalCore]
public readonly struct Meter
{
    private readonly int _reading;

    public Meter(int reading) => _reading = reading;

    public int Reading => _reading;

    public Meter Cleared() => new(0);
}
