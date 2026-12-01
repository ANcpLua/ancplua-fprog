using System;
using System.Buffers.Binary;

namespace Demo.Fp0102_PlatformConstant;

// The byte order is part of the format, so the core names it instead of asking the processor.
[Fprog.FunctionalCore]
public static class Bytes
{
    public static int Read(ReadOnlySpan<byte> data) => data.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(data) : 0;
}
