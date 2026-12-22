using System.Collections.Immutable;

namespace Demo.Fp0203_StaticMemberHandsOutStaticState;

// G1: an immutable list has nothing to clear. Reset returns the new state, and First reads the list it tested.
[Fprog.FunctionalCore]
public static class Registry
{
    private static readonly ImmutableArray<int> Items = [1, 2, 3];

    public static ImmutableArray<int> Reset() => [];

    public static int First() => Items.Length > 0 && Reset().IsEmpty ? Items[0] : -1;
}
