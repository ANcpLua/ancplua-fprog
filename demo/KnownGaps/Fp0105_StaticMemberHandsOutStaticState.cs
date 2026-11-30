using System.Collections.Generic;

namespace Demo.Fp0105_StaticMemberHandsOutStaticState;

// G1: Shared hands out the static list, and Reset clears it through that call. First tests the count, calls Reset
// and then reads an element that is gone: Items[0] throws ArgumentOutOfRangeException.
[Fprog.FunctionalCore]
public static class Registry
{
    private static readonly List<int> Items = [1, 2, 3];

    private static List<int> Shared() => Items;

    public static int Reset()
    {
        Shared().Clear();
        return 0;
    }

    public static int First() => Items.Count > 0 && Reset() == 0 ? Items[0] : -1;
}
