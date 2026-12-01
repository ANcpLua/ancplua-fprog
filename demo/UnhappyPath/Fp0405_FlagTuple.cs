using System.Collections.Immutable;

namespace Demo.Fp0405_FlagTuple;

[Fprog.FunctionalCore]
public static class Guests
{
    // D1: a caller can read Name without reading Found.
    public static (bool Found, string Name) Find(ImmutableArray<string> names, string wanted) // expect: FP0405
        => names.Contains(wanted) ? (true, wanted) : (false, "");
}

// The shell greets "Hello, " for a guest who is not on the list instead of returning null.
public static class Greeter
{
    public static string? Greet(ImmutableArray<string> names, string wanted) => "Hello, " + Guests.Find(names, wanted).Name;
}
