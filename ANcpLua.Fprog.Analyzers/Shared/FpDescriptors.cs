using Microsoft.CodeAnalysis;

namespace ancplua_fprog.Shared;

/// <summary>Creates every rule's descriptor the same way (AGENTS.md, "Conventions").</summary>
internal static class FpDescriptors
{
    private const string Category = "Functional";

    /// <summary>
    ///     A descriptor with category <c>Functional</c>, enabled by default, with default severity <c>Warning</c> and
    ///     no custom tags unless the call passes a <paramref name="severity" /> and <paramref name="customTags" /> of
    ///     its own, such as <see cref="WellKnownDiagnosticTags.NotConfigurable" /> for a rule that the compiler's
    ///     switches leave in place. Pass <paramref name="id" /> as a constant: release tracking (RS2000) reads it at the
    ///     call site.
    /// </summary>
    public static DiagnosticDescriptor Create(string id, string title, string messageFormat,
        DiagnosticSeverity severity = DiagnosticSeverity.Warning, params string[] customTags)
    {
        return new DiagnosticDescriptor(id, title, messageFormat, Category, severity, true, customTags: customTags);
    }
}
