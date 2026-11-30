namespace Demo.Fp0105_StructReplacesItself;

// Bug: Clear replaces the whole struct after it was built. A meter held in a field or an array element loses its
// reading, and the caller that asked for the reading gets the one that no longer exists.
[Fprog.FunctionalCore]
public struct Meter
{
    private readonly int _reading;

    public Meter(int reading) => _reading = reading;

    public int Reading => _reading;

    public int Clear()
    {
        var before = _reading;
        this = default; // expect: FP0105
        return before;
    }
}
