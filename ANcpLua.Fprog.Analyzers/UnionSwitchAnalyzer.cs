using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog;

/// <summary>FP0501 and FP0502: a switch over a union or closed class names each case it is for.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionSwitchAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor CatchAll = new(
        "FP0501", "Name the cases instead of catching them all",
        "A case added to '{0}' later would land here unnoticed. {1}.",
        "Unions", DiagnosticSeverity.Warning, true, helpLinkUri: Help.Link);

    private static readonly DiagnosticDescriptor Forgotten = new(
        "FP0502", "Give each case of a union a label",
        "This switch does nothing for {1} of '{0}', and the compiler checks only switch expressions. Add a label for each, with an empty body where nothing is to do.",
        "Unions", DiagnosticSeverity.Warning, true, helpLinkUri: Help.Link);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [CatchAll, Forgotten];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(SwitchExpression, OperationKind.SwitchExpression);
        context.RegisterOperationAction(SwitchStatement, OperationKind.Switch);
    }

    private static void SwitchExpression(OperationAnalysisContext context)
    {
        var expression = (ISwitchExpressionOperation)context.Operation;
        if (UnionCases.Of(expression.Value.Type, context.Compilation, context.CancellationToken) is not { } union)
            return;

        var before = new List<IPatternOperation>();
        foreach (var arm in expression.Arms)
        {
            if (arm.Guard is not null)
                continue; // The compiler still asks for an arm that takes the rest.

            if (union.TakesNewCase(arm.Pattern) is Takes.Always && !Throws(arm.Value))
                Report(context, union, expression.Value, arm.Pattern, before, arm.Pattern.Syntax.GetLocation());
            before.Add(arm.Pattern);
        }
    }

    private static void SwitchStatement(OperationAnalysisContext context)
    {
        var statement = (ISwitchOperation)context.Operation;
        if (UnionCases.Of(statement.Value.Type, context.Compilation, context.CancellationToken) is not { } union)
            return;

        var labels = statement.Cases.SelectMany(static section => section.Clauses)
            .OfType<IPatternCaseClauseOperation>().ToList();
        var catchesAll = false;
        foreach (var section in statement.Cases)
        foreach (var clause in section.Clauses)
        {
            var location = clause switch
            {
                IDefaultCaseClauseOperation { Syntax: DefaultSwitchLabelSyntax label } => label.Keyword.GetLocation(),
                IPatternCaseClauseOperation { Guard: null } label when union.TakesNewCase(label.Pattern) is Takes.Always
                    => label.Pattern.Syntax.GetLocation(),
                _ => null
            };
            if (location is null)
                continue;

            catchesAll = true;
            if (!section.Body.Any(Throws))
                Report(context, union, statement.Value, (clause as IPatternCaseClauseOperation)?.Pattern,
                    [.. labels.Where(label => label.Guard is null && label != clause).Select(static label => label.Pattern)], location);
        }

        var forgotten = union.Leaves
            .Where(@case => labels.All(label => union.TakesCase(label.Pattern, @case) is Takes.Never)).ToList();
        if (!catchesAll && forgotten.Count > 0 && statement.Syntax is SwitchStatementSyntax syntax)
            context.ReportDiagnostic(Diagnostic.Create(Forgotten, syntax.SwitchKeyword.GetLocation(), union.Name,
                string.Join(", ", forgotten.Select(@case => Spell(@case, statement)))));
    }

    /// <summary>The message holds the pattern to write, so that the fix needs no second look at the union.</summary>
    private static void Report(OperationAnalysisContext context, UnionCases union, IOperation value,
        IPatternOperation? catchAll, List<IPatternOperation> others, Location location)
    {
        var rest = union.Leaves
            .Where(@case => (catchAll is null || union.TakesCase(catchAll, @case) is not Takes.Never)
                            && others.All(other => union.TakesCase(other, @case) is not Takes.Always))
            .Select(@case => Spell(@case, value)).ToList();
        if (MayBeNull(value) && (catchAll is null || union.TakesNull(catchAll) is not Takes.Never)
                             && others.All(other => union.TakesNull(other) is not Takes.Always))
            rest.Add("null");

        context.ReportDiagnostic(Diagnostic.Create(CatchAll, location, union.Name, rest.Count > 0
            ? $"Write what it stands for: {string.Join(" or ", rest)}"
            : "Each case is named already, so delete it"));
    }

    private static string Spell(ITypeSymbol type, IOperation at) =>
        type.ToMinimalDisplayString(at.SemanticModel!, NullableFlowState.NotNull, at.Syntax.SpanStart);

    private static bool MayBeNull(IOperation value) =>
        value.Type is { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }
        || value.SemanticModel!.GetTypeInfo(value.Syntax).Nullability.FlowState is NullableFlowState.MaybeNull;

    // An arm that throws lets no new case pass unnoticed.
    private static bool Throws(IOperation body) => body switch
    {
        IThrowOperation => true,
        IConversionOperation conversion => Throws(conversion.Operand),
        IBlockOperation block => block.Operations.FirstOrDefault() is { } first && Throws(first),
        _ => false
    };
}

internal static class Help
{
    public const string Link = "https://github.com/ANcpLua/ancplua-fprog#rules";
}
