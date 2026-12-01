namespace Demo.Fp0501_NativeUnionCatchAll;

[Fprog.FunctionalCore]
public static class Shelter
{
    public sealed record Cat;
    public sealed record Dog;
    public sealed record Bird;
    public union Pet(Cat, Dog, Bird);

    // Each case is named, with the value the catch-all gave it, so a case added to Pet later gets a compiler warning
    // here.
    public static int Legs(Pet pet) => pet switch
    {
        Cat => 4,
        Dog => 2,
        Bird => 2,
        null => 2,
    };
}
