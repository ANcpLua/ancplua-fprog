using System.Collections.Generic;

namespace Demo.Fp0203_StaticMemberHandsOutStaticState;

// G1: Shared hands out the static list, and Reset clears it through that call. First tests the count, calls Reset
// and then reads an element that is gone: Items[0] throws ArgumentOutOfRangeException. FP0105 does not follow the
// static call, and FP0302 relies on the other rules; FP0203 reports the mutable list where it is declared.
[Fprog.FunctionalCore]
public static class Registry
{
    private static readonly List<int> Items = [1, 2, 3]; // expect: FP0203

    private static List<int> Shared() => Items;

    public static int Reset()
    {
        Shared().Clear();
        return 0;
    }

    public static int First() => Items.Count > 0 && Reset() == 0 ? Items[0] : -1;
}
