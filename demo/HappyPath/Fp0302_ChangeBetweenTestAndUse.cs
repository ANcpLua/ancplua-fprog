using System.Collections.Generic;

namespace Demo.Fp0302_ChangeBetweenTestAndUse;

// Correct: the count is read once and tested where it is used; clearing the dictionary does not change it.
[Fprog.FunctionalCore]
public static class Shares
{
    public static int PerKey(int total)
    {
        var byId = new Dictionary<int, int> { [1] = 1 };
        var count = byId.Keys.Count;
        byId.Clear();
        return count == 0 ? 0 : total / count;
    }
}
