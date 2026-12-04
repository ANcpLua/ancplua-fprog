using System;
using Fprog;

namespace Demo.Fp0102_UriTryCreate;

// Correct: the shell parses the URI text with Uri.TryCreate and passes the result in, so the core reads neither the
// platform's path rules nor registered scheme parsers.
[Fprog.FunctionalCore]
public static class Links
{
    public static bool IsLink(Option<Uri> link) => link switch
    {
        Some<Uri> => true,
        None => false,
    };
}
