using Microsoft.CodeAnalysis;

namespace ancplua_fprog.Shared;

/// <summary>Creates every rule's descriptor the same way (CLAUDE.md, "Conventions").</summary>
internal static class FpDescriptors
{
    /// <summary>The category of the rules that run because of <c>[Fprog.FunctionalCore]</c>.</summary>
    private const string FunctionalCategory = "Functional";

    /// <summary>The category of the rules that run on every union and closed class of the compilation.</summary>
    private const string UnionsCategory = "Unions";

    /// <summary>
    ///     A rule that runs because of <c>[Fprog.FunctionalCore]</c>: category <c>Functional</c>, default severity
    ///     <c>Error</c>, enabled by default. The attribute is the opt-in, so a finding fails the build without further
    ///     setup, and the owner lowers a rule in <c>.editorconfig</c>. <paramref name="customTags" /> holds tags such as
    ///     <see cref="WellKnownDiagnosticTags.NotConfigurable" /> for a rule that the compiler's switches leave in place.
    ///     Pass <paramref name="id" /> as a constant: release tracking (RS2000) reads it at the call site.
    /// </summary>
    public static DiagnosticDescriptor Functional(string id, string title, string messageFormat,
        params string[] customTags)
    {
        return new DiagnosticDescriptor(id, title, messageFormat, FunctionalCategory, DiagnosticSeverity.Error, true,
            customTags: customTags);
    }

    /// <summary>
    ///     A rule that runs on every union in the compilation, marked or not: category <c>Unions</c>, default severity
    ///     <c>Warning</c>, enabled by default, no custom tags. It reports on install in code that nobody marked, so it
    ///     starts as a warning, and <c>dotnet_analyzer_diagnostic.category-Unions.severity = error</c> raises it.
    ///     Pass <paramref name="id" /> as a constant: release tracking (RS2000) reads it at the call site.
    /// </summary>
    public static DiagnosticDescriptor Unions(string id, string title, string messageFormat)
    {
        return new DiagnosticDescriptor(id, title, messageFormat, UnionsCategory, DiagnosticSeverity.Warning, true);
    }
}
