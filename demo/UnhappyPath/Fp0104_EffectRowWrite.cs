using System;
using System.Buffers.Binary;

namespace Demo.Fp0104_EffectRowWrite;

// Bug (H1): the "pure" function writes four bytes into the span the caller passed, and the caller sees them after
// the call. The length test satisfies FP0302; the member table names the destination as what the call writes.
[Fprog.FunctionalCore]
public static class Writers
{
    public static int Write(Span<byte> destination, int value)
    {
        if (destination.Length < 4)
            return 0;

        BinaryPrimitives.WriteInt32LittleEndian(destination, value); // expect: FP0104
        return 4;
    }
}
