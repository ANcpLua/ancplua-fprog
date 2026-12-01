using System.Collections.Immutable;
using Demo.Fp0405_FlagTuple.Domain;
using Fprog;

namespace Demo.Fp0405_FlagTuple;

// The core lookup lives in the domain project, ReferencedTypes/Guests.cs. That project defines FPROG_TYPES and owns
// Fprog.Option<T>; this project references it, compiles no copy of its own and matches on the result.
public static class Greeter
{
    public static string Greet(ImmutableArray<string> names, string wanted) => Guests.Find(names, wanted) switch
    {
        Some<string> guest => "Hello, " + guest.Value,
        None => "Not on the list",
    };
}
