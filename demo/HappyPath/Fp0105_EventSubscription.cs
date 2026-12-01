using System;

namespace Demo.Fp0105_EventSubscription;

[Fprog.FunctionalCore]
public sealed class Quotes
{
    private readonly Func<decimal, decimal>? _discount;

    public Quotes()
    {
    }

    private Quotes(Func<decimal, decimal>? discount) => _discount = discount;

    public Quotes WithDiscount(Func<decimal, decimal> discount) => new(_discount + discount);

    public Quotes WithoutDiscount(Func<decimal, decimal> discount) => new(_discount - discount);

    public decimal Quote(decimal total) => _discount?.Invoke(total) ?? total;
}
