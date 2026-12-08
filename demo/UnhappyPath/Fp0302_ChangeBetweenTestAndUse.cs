using System.Collections.Generic;
using System.Collections.Immutable;
using Fprog;

namespace Demo.Fp0302_ChangeBetweenTestAndUse;

// Bug: the test holds when it runs, and the member changes what the use reads before the use runs. The keys view
// follows its dictionary, so removing the only key leaves keys.Count at 0 and the division throws DivideByZeroException.
[Fprog.FunctionalCore]
public static class Shares
{
    public static Option<int> PerKey(ImmutableArray<int> ids, int excludedId, int total)
    {
        var byId = new Dictionary<int, int>();
        foreach (var id in ids)
            byId[id] = 1;

        var keys = byId.Keys;
        if (keys.Count == 0)
            return new None();

        byId.Remove(excludedId);
        return new Some<int>(total / keys.Count); // expect: FP0302
    }
}
