using System;

namespace Demo.Fp0102_UriTryCreate;

[Fprog.FunctionalCore]
public static class Links
{
    // U1: Uri.TryCreate runs the parser of new Uri(text), which FP0102 reports for the platform and the registered
    // schemes: "/etc/hosts" gives file:///etc/hosts on macOS and Linux, and UriParser.Register changes the result for
    // its scheme. TryCreate has no row in the member table, and FP0302's text for new Uri(text) names it.
    public static bool IsLink(string text) => Uri.TryCreate(text, UriKind.Absolute, out _);
}
