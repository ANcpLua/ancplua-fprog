using System;
using System.Buffers.Binary;
using System.Text;

namespace Demo.Fp0104_EffectWithoutOwner;

[Fprog.FunctionalCore]
public static class Writers
{
    // H1: writes four bytes into the caller's span. The length test satisfies FP0302; no rule knows the write.
    public static int Write(Span<byte> destination, int value)
    {
        if (destination.Length < 4)
            return 0;

        BinaryPrimitives.WriteInt32LittleEndian(destination, value);
        return 4;
    }

    // H2: changes which encodings every later Encoding.GetEncoding call in the process finds.
    public static int Register(EncodingProvider provider)
    {
        Encoding.RegisterProvider(provider);
        return 0;
    }
}
