using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog;

/// <summary>FP0404: a union made without a case, which a switch that names every case throws on.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyUnionAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FP0404", "Create a union from one of its cases",
        "This '{0}' holds no case, and a switch that names every case throws on it. Create it from a case; for \"nothing\", use '{0}?' and null.",
        "Unions", DiagnosticSeverity.Warning, true, helpLinkUri: Help.Link);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.DefaultValue, OperationKind.ObjectCreation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var value = context.Operation;
        if (value.IsImplicit
            || value is IObjectCreationOperation and not
                { Constructor: { IsImplicitlyDeclared: true, Parameters.Length: 0 }, Initializer: null }
            || value.Type is not INamedTypeSymbol { TypeKind: TypeKind.Struct, IsUnion: true } union
            || !IsDeclaredAsUnion(union, context)
            || IsUnusedOutput(value))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Rule, value.Syntax.GetLocation(), union.Name));
    }

    // A struct with a [Union] attribute of its own can give its zero value a case; what `union` declares cannot.
    private static bool IsDeclaredAsUnion(INamedTypeSymbol union, OperationAnalysisContext context) =>
        union.DeclaringSyntaxReferences.IsEmpty
            ? union.GetMembers("Value").OfType<IPropertySymbol>().Any(static value =>
                value.GetMethod is { } getter && getter.GetAttributes().Any(static attribute =>
                    attribute.AttributeClass?.Name == "CompilerGeneratedAttribute"))
            : union.DeclaringSyntaxReferences.Any(reference =>
                reference.GetSyntax(context.CancellationToken) is UnionDeclarationSyntax);

    // `value = default; return false;` in a Try method: the caller is told not to read it.
    private static bool IsUnusedOutput(IOperation value)
    {
        var parent = value.Parent;
        while (parent is IConversionOperation)
            parent = parent.Parent;
        return parent is ISimpleAssignmentOperation { Target: IParameterReferenceOperation { Parameter.RefKind: RefKind.Out } };
    }
}
