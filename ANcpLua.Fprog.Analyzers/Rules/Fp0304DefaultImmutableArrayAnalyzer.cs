using System.Collections.Immutable;
using ancplua_fprog.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog.Rules;

/// <summary>
///     FP0304 reports creating the default <c>ImmutableArray&lt;T&gt;</c> in the functional core. It wraps no array, so
///     <c>Length</c>, the indexer and a list pattern throw <c>NullReferenceException</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Fp0304DefaultImmutableArrayAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = FpDescriptors.Functional(
        "FP0304",
        "Create an empty ImmutableArray<T> with [] or ImmutableArray<T>.Empty",
        "The default ImmutableArray<{0}> wraps no array, so Length, the indexer and a list pattern throw NullReferenceException; write [] or ImmutableArray<{0}>.Empty, and test a value from outside the core with IsDefault or IsDefaultOrEmpty");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.DefaultValue, OperationKind.ObjectCreation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.IsImplicit
            || operation.Type is not INamedTypeSymbol { Name: "ImmutableArray", Arity: 1, ContainingType: null } array
            || !Mutators.IsCollectionsChild(array.ContainingNamespace, "Immutable")
            || operation is not (IDefaultValueOperation
                or IObjectCreationOperation { Constructor: { IsImplicitlyDeclared: true, Parameters.Length: 0 } })
            || !CoreScope.IsInCore(context.ContainingSymbol))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Rule, operation.Syntax.GetLocation(),
            array.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }
}
