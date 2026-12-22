namespace Demo.Fp0801_CoreCallsNonCoreCode;

// Correct: the core describes the save for the shell to run, and computes the next number from the counter the shell
// passes in.
[Fprog.FunctionalCore]
public sealed record SaveOrder(string Order);

[Fprog.FunctionalCore]
public static class Orders
{
    public static SaveOrder Place(string order) => new(order);
    public static int Next(int counter) => counter + 1;
}
