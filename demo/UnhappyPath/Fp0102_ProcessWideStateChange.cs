using System.Text;

namespace Demo.Fp0102_ProcessWideStateChange;

// Bug (H2): the "pure" function changes which encodings every later Encoding.GetEncoding call in the process finds.
[Fprog.FunctionalCore]
public static class Setup
{
    public static int Register(EncodingProvider provider)
    {
        Encoding.RegisterProvider(provider); // expect: FP0102
        return 0;
    }
}
