using System.Collections.Immutable;
using Fprog;

namespace Demo.Fp0302_NegativeArraySize;

// Correct: the remainder is tested before the creation, and a page past the last item is a None.
[Fprog.FunctionalCore]
public static class Paging
{
    public static Option<ImmutableArray<string>> Slots(ImmutableArray<string> items, int skip)
    {
        var size = items.Length - skip;
        if (size < 0)
            return new None();

        var remaining = new string[size];
        return new Some<ImmutableArray<string>>([.. remaining]);
    }
}
