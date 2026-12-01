namespace Demo.Fp0501_NativeUnionCatchAll;

[Fprog.FunctionalCore]
public static class Shelter
{
    public sealed record Cat;
    public sealed record Dog;
    public sealed record Bird;
    public union Pet(Cat, Dog, Bird);

    // Bug: the catch-all takes the empty Pet and every case added to Pet later, which then gets 0 legs without a
    // warning.
    public static int Legs(Pet pet) => pet switch
    {
        Cat => 4,
        Dog => 4,
        Bird => 2,
        _ => 0, // expect: FP0501
    };
}
