using Fprog;

namespace Demo.Fp0302_Division;

[Fprog.FunctionalCore]
public static class Sharing
{
    public static Option<(long Each, long Leftover)> Divide(int total, int recipients)
        => recipients > 0
            ? new Some<(long Each, long Leftover)>(((long)total / recipients, (long)total % recipients))
            : new None();
}
