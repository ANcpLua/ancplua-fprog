using System;
using System.IO;

namespace ancplua_fprog.Tests.Shared;

/// <summary>
///     The source files the package compiles into a consuming project (AGENTS.md, "Package and release"), embedded
///     into the test assembly from <c>ANcpLua.Fprog.Analyzers/contentFiles</c>.
/// </summary>
internal static class PackageSources
{
    private const string GeneratedHeaderEnd = "// </auto-generated>";

    /// <summary><c>FprogTypes.cs</c> as the package ships it.</summary>
    public static string FprogTypes { get; } = Read("FprogTypes.cs");

    /// <summary><c>FprogTypes.cs</c> in a project that defines <c>FPROG_TYPES</c>.</summary>
    public static string FprogTypesWithDefine { get; } = "#define FPROG_TYPES\n" + FprogTypes;

    /// <summary>
    ///     <c>FprogTypes.cs</c> in a project that defines <c>FPROG_TYPES</c>, without the <c>auto-generated</c> header
    ///     that keeps a consumer's analyzers off the file, so that a test holds its declarations to every rule.
    /// </summary>
    public static string FprogTypesAnalyzed { get; } = "#define FPROG_TYPES\n"
                                                      + FprogTypes[(FprogTypes.IndexOf(GeneratedHeaderEnd, StringComparison.Ordinal)
                                                                    + GeneratedHeaderEnd.Length)..];

    private static string Read(string name)
    {
        using var stream = typeof(PackageSources).Assembly.GetManifestResourceStream(name)
                           ?? throw new InvalidOperationException($"The test assembly embeds no resource '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
