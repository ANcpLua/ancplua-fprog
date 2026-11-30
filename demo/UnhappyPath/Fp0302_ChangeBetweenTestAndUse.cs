using System.Collections.Generic;

namespace Demo.Fp0302_ChangeBetweenTestAndUse;

// Bug: the test holds when it runs, and the member changes what the use reads before the use runs. The keys view
// follows its dictionary, so it is empty after Clear and the division throws DivideByZeroException.
[Fprog.FunctionalCore]
public static class Shares
{
    public static int PerKey(int total)
    {
        var byId = new Dictionary<int, int> { [1] = 1 };
        var keys = byId.Keys;
        if (keys.Count == 0)
            return 0;

        byId.Clear();
        return total / keys.Count; // expect: FP0302
    }
}
