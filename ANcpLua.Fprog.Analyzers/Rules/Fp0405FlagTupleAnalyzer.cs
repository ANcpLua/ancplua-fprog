using System.Collections.Immutable;
using System.Linq;
using ancplua_fprog.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ancplua_fprog.Rules;

/// <summary>
///     FP0405: core code writes a flag tuple, a tuple with a <c>bool</c> element and an element of another type, in
///     the result type of a member, local function, lambda or delegate.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Fp0405FlagTupleAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = FpDescriptors.Functional(
        "FP0405",
        "Return a union instead of a flag tuple",
        "Return Fprog.Option<T> or Fprog.Result<T, TError>, which the package compiles into the project that defines FPROG_TYPES, or a union of your own in place of '{0}', because a flag tuple lets the caller read the value without reading the flag; a bool that is data of its own goes into a record. Handle the missing or error case explicitly at callers instead of keeping the unchecked placeholder value.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeResultType,
            SyntaxKind.MethodDeclaration, SyntaxKind.LocalFunctionStatement, SyntaxKind.ParenthesizedLambdaExpression,
            SyntaxKind.PropertyDeclaration, SyntaxKind.IndexerDeclaration, SyntaxKind.OperatorDeclaration,
            SyntaxKind.ConversionOperatorDeclaration, SyntaxKind.DelegateDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzePositionalProperties,
            SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration);
    }

    private static void AnalyzeResultType(SyntaxNodeAnalysisContext context)
    {
        var resultType = context.Node switch
        {
            MethodDeclarationSyntax method => method.ReturnType,
            LocalFunctionStatementSyntax local => local.ReturnType,
            ParenthesizedLambdaExpressionSyntax lambda => lambda.ReturnType,
            BasePropertyDeclarationSyntax property => property.Type,
            OperatorDeclarationSyntax @operator => @operator.ReturnType,
            ConversionOperatorDeclarationSyntax conversion => conversion.Type,
            DelegateDeclarationSyntax @delegate => @delegate.ReturnType,
            _ => null
        };

        if (resultType is not null && CoreScope.IsInCore(context.ContainingSymbol))
            ReportFlagTuples(context, resultType);
    }

    /// <summary>A positional parameter of a record declares a property whose type the parameter writes.</summary>
    private static void AnalyzePositionalProperties(SyntaxNodeAnalysisContext context)
    {
        var record = (RecordDeclarationSyntax)context.Node;
        if (record.ParameterList is not { } parameters
            || context.SemanticModel.GetDeclaredSymbol(record, context.CancellationToken) is not { } type
            || !CoreScope.IsInCore(type))
            return;

        foreach (var parameter in parameters.Parameters)
            if (parameter.Type is { } parameterType && DeclaresProperty(type, parameter))
                ReportFlagTuples(context, parameterType);
    }

    private static bool DeclaresProperty(INamedTypeSymbol type, ParameterSyntax parameter)
    {
        return type.GetMembers(parameter.Identifier.ValueText).OfType<IPropertySymbol>()
            .Any(property => property.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() == parameter));
    }

    private static void ReportFlagTuples(SyntaxNodeAnalysisContext context, TypeSyntax resultType)
    {
        foreach (var type in resultType.DescendantNodesAndSelf().OfType<TypeSyntax>())
            if (!IsPartOfName(type)
                && context.SemanticModel.GetTypeInfo(type, context.CancellationToken).Type is INamedTypeSymbol
                    { IsTupleType: true } tuple
                && IsFlagTuple(tuple))
                context.ReportDiagnostic(Diagnostic.Create(Rule, type.GetLocation(), type.ToString()));
    }

    /// <summary>The parts of a qualified name bind as a whole: <c>System.ValueTuple&lt;bool, int&gt;</c> is one type.</summary>
    private static bool IsPartOfName(TypeSyntax type)
    {
        return type.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax;
    }

    /// <summary>A tuple with a <c>bool</c> element and an element of another type. All-<c>bool</c> tuples are flags.</summary>
    private static bool IsFlagTuple(INamedTypeSymbol tuple)
    {
        var flag = false;
        var value = false;
        foreach (var element in tuple.TupleElements)
            if (element.Type.SpecialType == SpecialType.System_Boolean)
                flag = true;
            else
                value = true;

        return flag && value;
    }
}
