using System.Collections.Immutable;

namespace Demo.Fp0105_StateHeldInAField;

// Correct: the price follows from the arguments alone, so the same call gives the same price every time.
[Fprog.FunctionalCore]
public static class Pricing
{
    public static decimal Price(string sku, decimal basePrice) => basePrice * 1.2m;
}

// Correct: Add and Bump return a new basket; the fields never change after construction.
[Fprog.FunctionalCore]
public sealed class Basket
{
    private readonly ImmutableList<string> _items;
    private readonly int _total;

    public Basket() : this([], 0)
    {
    }

    private Basket(ImmutableList<string> items, int total)
    {
        _items = items;
        _total = total;
    }

    public int Count => _items.Count;

    public int Total => _total;

    public Basket Add(string item) => new(_items.Add(item), _total);

    public Basket Bump() => new(_items, _total + 1);
}
