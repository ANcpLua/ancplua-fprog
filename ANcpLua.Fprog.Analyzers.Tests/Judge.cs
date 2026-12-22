using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Basic.Reference.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ancplua_fprog.Tests;

/// <summary>Compiles C# in memory, asks the analyzers about it and runs it: the running program is the judge.</summary>
internal static class Judge
{
    private const string Usings = "global using System; global using System.Collections.Generic; global using System.Linq;";

    private static readonly CSharpParseOptions s_parse = new(LanguageVersion.CSharp15);

    private static readonly CSharpCompilation s_empty = CSharpCompilation.Create("Judged",
        [CSharpSyntaxTree.ParseText(Usings, s_parse)], Net110.References.All,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    public static CSharpCompilation Compile(params string[] sources) =>
        s_empty.AddSyntaxTrees(sources.Select(static source => CSharpSyntaxTree.ParseText(source, s_parse)));

    public static CSharpCompilation MustCompile(params string[] sources)
    {
        var compilation = Compile(sources);
        AssertNone(Problems(compilation).Where(static problem => problem.Severity is DiagnosticSeverity.Error));
        return compilation;
    }

    public static void AssertNone(IEnumerable<Diagnostic> problems)
    {
        var first = problems.Take(5).Select(static problem =>
            $"{problem.Id} {problem.GetMessage(null)} in {problem.Location.SourceTree?.GetText(CancellationToken.None).Lines[problem.Location.GetLineSpan().StartLinePosition.Line]}");
        Assert.AreEqual("", string.Join('\n', first));
    }

    /// <summary>The compiler's own errors and warnings.</summary>
    public static ImmutableArray<Diagnostic> Problems(Compilation compilation) =>
        [.. compilation.GetDiagnostics().Where(static problem => problem.Severity >= DiagnosticSeverity.Warning)];

    public static async Task<ImmutableArray<Diagnostic>> FindingsAsync(Compilation compilation, CancellationToken cancellationToken)
    {
        var findings = await compilation.WithAnalyzers([new UnionSwitchAnalyzer(), new EmptyUnionAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(cancellationToken);
        Assert.IsEmpty(findings.Where(static finding => finding.Id == "AD0001"), "an analyzer crashed");
        return [.. findings.OrderBy(static finding => finding.Location.SourceSpan.Start)];
    }

    /// <summary>The rule and the text it points at, one line per finding.</summary>
    public static async Task<string> ReportAsync(string source, CancellationToken cancellationToken)
    {
        var findings = await FindingsAsync(MustCompile(source), cancellationToken);
        return string.Join('\n', findings.Select(static finding =>
            $"{finding.Id} {finding.Location.SourceTree!.GetText(CancellationToken.None).ToString(finding.Location.SourceSpan)}"));
    }

    public static MetadataReference AsReference(Compilation compilation)
    {
        using var stream = new MemoryStream();
        Assert.IsTrue(compilation.Emit(stream).Success);
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    public static Assembly Load(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.IsTrue(emitted.Success, string.Join('\n', emitted.Diagnostics.Take(3)));
        stream.Position = 0;
        return new AssemblyLoadContext(null, isCollectible: true).LoadFromStream(stream);
    }

    /// <summary>What a static method answers, or the name of the exception it throws.</summary>
    public static string Answer(MethodInfo method, params object?[] arguments)
    {
        try
        {
            return method.Invoke(null, arguments)?.ToString() ?? "null";
        }
        catch (TargetInvocationException failure) when (failure.InnerException is not null)
        {
            return failure.InnerException.GetType().Name;
        }
    }
}
