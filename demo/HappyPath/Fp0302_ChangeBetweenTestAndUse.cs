using System.Collections.Generic;
using System.Collections.Immutable;
using Fprog;

namespace Demo.Fp0302_ChangeBetweenTestAndUse;

// Correct: the count is tested after Remove changed the dictionary, so removing the last key gives None.
[Fprog.FunctionalCore]
public static class Shares
{
    public static Option<int> PerKey(ImmutableArray<int> ids, int excludedId, int total)
    {
        var byId = new Dictionary<int, int>();
        foreach (var id in ids)
            byId[id] = 1;

        var keys = byId.Keys;
        byId.Remove(excludedId);
        return keys.Count == 0 ? new None() : new Some<int>(total / keys.Count);
    }
}
