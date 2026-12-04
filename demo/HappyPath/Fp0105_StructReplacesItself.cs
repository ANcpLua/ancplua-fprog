namespace Demo.Fp0105_StructReplacesItself;

// Correct: Clear returns a cleared meter and leaves this one as it was built, so its Reading still gives the reading.
[Fprog.FunctionalCore]
public struct Meter
{
    private readonly int _reading;

    public Meter(int reading) => _reading = reading;

    public int Reading => _reading;

    public Meter Clear() => new(0);
}
