using Fprog;

namespace Demo.Fp0302_Downcast;

// Correct: a charge that is not Fixed gives None, where the cast threw.
[Fprog.FunctionalCore]
public static class Invoice
{
    public interface ICharge;

    public sealed record Fixed(decimal Amount) : ICharge;

    public sealed record Waived(string Reason) : ICharge;

    public static Option<decimal> Total(ICharge charge)
        => charge is Fixed fixedCharge ? new Some<decimal>(fixedCharge.Amount) : new None();
}
