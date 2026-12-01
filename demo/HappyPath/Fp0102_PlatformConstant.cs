using System;
using System.Buffers.Binary;
using Fprog;

namespace Demo.Fp0102_PlatformConstant;

// The byte order is part of the format: the format stores the low byte first, so the core names that order instead of
// asking the processor, and BinaryPrimitives reads in it on every processor.
[Fprog.FunctionalCore]
public static class Bytes
{
    public static bool LowByteFirst() => true;

    internal static Option<int> Read(ReadOnlySpan<byte> data)
        => data.Length >= 4 ? new Some<int>(BinaryPrimitives.ReadInt32LittleEndian(data)) : new None();
}
