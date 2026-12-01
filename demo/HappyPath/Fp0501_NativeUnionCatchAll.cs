namespace Demo.Fp0501_NativeUnionCatchAll;

[Fprog.FunctionalCore]
public static class Shelter
{
    public sealed record Cat;
    public sealed record Dog;
    public sealed record Bird;
    public union Pet(Cat, Dog, Bird);

    // Each case is named, and the null arm takes the empty Pet, so a case added to Pet later gets a compiler warning
    // here.
    public static int Legs(Pet pet) => pet switch
    {
        Cat => 4,
        Dog => 4,
        Bird => 2,
        null => 0,
    };
}
