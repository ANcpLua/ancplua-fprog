namespace Demo.Fp0105_FieldKeywordInGetter;

// Bug: every read of Visits counts itself, so two reads give two values. A guard such as
// Visits != 0 ? total / Visits : 0 divides by a value that the test never saw.
[Fprog.FunctionalCore]
public sealed class Counter
{
    public int Visits => ++field; // expect: FP0105
}
