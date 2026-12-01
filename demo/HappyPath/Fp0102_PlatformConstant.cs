namespace Demo.Fp0102_PlatformConstant;

// The byte order is part of the format, which stores the low byte first, so the core names that order instead of asking
// the processor.
[Fprog.FunctionalCore]
public static class Bytes
{
    public static bool LowByteFirst() => true;
}
