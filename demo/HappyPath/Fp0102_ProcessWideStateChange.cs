using System.Text;

namespace Demo.Fp0102_ProcessWideStateChange;

// Correct: the core returns the provider, and the shell registers it once at startup, so no core call changes which
// encodings Encoding.GetEncoding finds in the process.
[Fprog.FunctionalCore]
public static class Setup
{
    public static EncodingProvider Register(EncodingProvider provider) => provider;
}
