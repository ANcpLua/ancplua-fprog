using System.Buffers.Binary;
using System.Collections.Immutable;

namespace Demo.Fp0104_EffectRowWrite;

// Correct: the bytes go into a buffer the function creates, and the function returns them; the shell copies them
// where it needs them.
[Fprog.FunctionalCore]
public static class Writers
{
    public static ImmutableArray<byte> Write(int value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        return [.. buffer];
    }
}
