using System;

namespace Demo.Fp0102_UriTryCreate;

[Fprog.FunctionalCore]
public static class Links
{
    // U1: Uri.TryCreate runs the same parser as new Uri(text): "/etc/hosts" gives file:///etc/hosts on macOS and
    // Linux, and UriParser.Register changes the result for its scheme.
    public static bool IsLink(string text) => Uri.TryCreate(text, UriKind.Absolute, out _); // expect: FP0102
}
