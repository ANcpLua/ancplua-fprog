using System.Collections.Immutable;
using Fprog;

namespace Demo.Fp0405_FlagTuple.Domain;

public static class Guests
{
    public static Option<string> Find(ImmutableArray<string> names, string wanted)
        => names.Contains(wanted) ? new Some<string>(wanted) : new None();
}
