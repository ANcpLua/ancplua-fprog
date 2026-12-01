using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using ancplua_fprog.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace ancplua_fprog.Rules;

/// <summary>
///     Reports the switches in source that silence a rule for code of the functional core: a
///     <c>#pragma warning disable</c> that names an FP rule, or no rule, over lines that hold code of a core type, and a
///     <c>[SuppressMessage]</c> or <c>[UnconditionalSuppressMessage]</c> whose check id is an FP rule, inside a core
///     type or at assembly or module level where it reaches one. The descriptor is an error tagged
///     <see cref="WellKnownDiagnosticTags.NotConfigurable" />, so <c>#pragma</c>, <c>NoWarn</c> and
///     <c>.editorconfig</c> leave the finding in place (AGENTS.md, rule catalog).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Fp0901SourceSuppressionAnalyzer : DiagnosticAnalyzer
{
    private const string EveryRule = "every rule";

    private static readonly DiagnosticDescriptor Rule = FpDescriptors.Create(
        "FP0901",
        "Switch rules off in .editorconfig, not in the source of the functional core",
        "{0} switches off {1} in the functional core; remove it and change the code as the finding says: a rule is switched off in .editorconfig, where the owner sees it",
        DiagnosticSeverity.Error,
        WellKnownDiagnosticTags.NotConfigurable);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var core = new CoreDeclarations(start.Compilation);
            start.RegisterSemanticModelAction(AnalyzePragmas);
            start.RegisterSyntaxNodeAction(node => AnalyzeAttribute(node, core), SyntaxKind.Attribute);
        });
    }

    private static void AnalyzePragmas(SemanticModelAnalysisContext context)
    {
        var root = context.SemanticModel.SyntaxTree.GetRoot(context.CancellationToken);
        if (!root.ContainsDirectives)
            return;

        var pragmas = new List<PragmaWarningDirectiveTriviaSyntax>();
        foreach (var trivia in root.DescendantTrivia(static node => node.ContainsDirectives))
            if (trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax { IsActive: true } pragma)
                pragmas.Add(pragma);

        for (var index = 0; index < pragmas.Count; index++)
        {
            var pragma = pragmas[index];
            if (!pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword))
                continue;

            if (pragma.ErrorCodes.Count == 0)
            {
                if (HoldsCoreCode(context, root, Region(pragma, pragmas, index, null, root.FullSpan.End)))
                    context.ReportDiagnostic(Diagnostic.Create(Rule, pragma.DisableOrRestoreKeyword.GetLocation(),
                        "'#pragma warning disable'", EveryRule));
                continue;
            }

            foreach (var code in pragma.ErrorCodes)
            {
                if (code is not IdentifierNameSyntax { Identifier.ValueText: var id } || !IsRuleId(id))
                    continue;

                if (HoldsCoreCode(context, root, Region(pragma, pragmas, index, id, root.FullSpan.End)))
                    context.ReportDiagnostic(Diagnostic.Create(Rule, code.GetLocation(), "'#pragma warning disable'",
                        id));
            }
        }
    }

    /// <summary>
    ///     The text a <c>#pragma warning disable</c> switches off for <paramref name="id" />, or for every warning when
    ///     it is null: up to the next <c>#pragma warning restore</c> that names it or names nothing, or to the end of
    ///     the file. The compiler matches ids case-sensitively, and only <c>restore</c> ends the region.
    /// </summary>
    private static TextSpan Region(PragmaWarningDirectiveTriviaSyntax disable,
        List<PragmaWarningDirectiveTriviaSyntax> pragmas, int index, string? id, int end)
    {
        var start = disable.FullSpan.End;
        for (var next = index + 1; next < pragmas.Count; next++)
        {
            var pragma = pragmas[next];
            if (pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.RestoreKeyword)
                && (pragma.ErrorCodes.Count == 0 || id is not null && Names(pragma, id)))
                return TextSpan.FromBounds(start, pragma.FullSpan.Start);
        }

        return TextSpan.FromBounds(start, end);
    }

    private static bool Names(PragmaWarningDirectiveTriviaSyntax pragma, string id)
    {
        foreach (var code in pragma.ErrorCodes)
            if (code is IdentifierNameSyntax name && string.Equals(name.Identifier.ValueText, id, StringComparison.Ordinal))
                return true;

        return false;
    }

    /// <summary>
    ///     True when a token in <paramref name="region" /> belongs to a core type or to a top-level statement of a core
    ///     program; comments and directives are no code. The tokens of the region run from its first to its last
    ///     token, and a declaration has a token among them exactly when its span overlaps that stretch. Types are
    ///     declared in the compilation unit, in namespaces and in other types, so the walk descends into nothing else.
    /// </summary>
    private static bool HoldsCoreCode(SemanticModelAnalysisContext context, SyntaxNode root, TextSpan region)
    {
        var first = root.FindToken(region.Start);
        var last = root.FindToken(region.End).GetPreviousToken();
        if (first.SpanStart < region.Start || first.IsKind(SyntaxKind.EndOfFileToken) || last.Span.End > region.End
            || first.SpanStart >= last.Span.End)
            return false;

        var code = TextSpan.FromBounds(first.SpanStart, last.Span.End);
        var model = context.SemanticModel;
        foreach (var node in root.DescendantNodes(code, static node =>
                     node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax))
        {
            if (!node.Span.OverlapsWith(code))
                continue;

            var symbol = node switch
            {
                BaseTypeDeclarationSyntax or DelegateDeclarationSyntax => model.GetDeclaredSymbol(node,
                    context.CancellationToken),
                GlobalStatementSyntax => model.GetEnclosingSymbol(node.SpanStart, context.CancellationToken),
                _ => null
            };
            if (symbol is not null && CoreScope.IsInCore(symbol))
                return true;
        }

        return false;
    }

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context, CoreDeclarations core)
    {
        var attribute = (AttributeSyntax)context.Node;
        if (attribute is not { ArgumentList.Arguments.Count: >= 2, Parent: AttributeListSyntax list })
            return;

        var level = list.Target?.Identifier.Kind() switch
        {
            SyntaxKind.AssemblyKeyword => "assembly: ",
            SyntaxKind.ModuleKeyword => "module: ",
            _ => null
        };
        if (level is null && !CoreScope.IsInCore(context.ContainingSymbol))
            return;

        if (context.SemanticModel.GetOperation(attribute, context.CancellationToken) is not IAttributeOperation
            {
                Operation: IObjectCreationOperation { Constructor.ContainingType: { } type } creation
            }
            || !IsSuppressionAttribute(type))
            return;

        var id = RuleIdOf(StringArgument(creation, "checkId"));
        if (id is null)
            return;

        if (level is not null && !core.Reaches(Named(creation, "Scope"), Named(creation, "Target")))
            return;

        var span = attribute.GetLocation().GetMappedLineSpan();
        var where = string.Format(CultureInfo.InvariantCulture, "'[{0}{1}]' at {2}({3},{4})", level,
            type.Name.Substring(0, type.Name.Length - "Attribute".Length), span.Path,
            span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1);
        // A source location inside the attributed symbol would be suppressed by the attribute this reports.
        context.ReportDiagnostic(Diagnostic.Create(Rule, Location.None, where, id));
    }

    private static bool IsSuppressionAttribute(INamedTypeSymbol type)
    {
        return type is
               {
                   Name: "SuppressMessageAttribute" or "UnconditionalSuppressMessageAttribute",
                   ContainingType: null,
                   ContainingNamespace:
                   {
                       Name: "CodeAnalysis",
                       ContainingNamespace:
                       {
                           Name: "Diagnostics",
                           ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
                       }
                   }
               };
    }

    private static string? StringArgument(IObjectCreationOperation creation, string parameter)
    {
        foreach (var argument in creation.Arguments)
            if (argument.Parameter?.Name == parameter)
                return argument.Value.ConstantValue is { HasValue: true, Value: string value } ? value : null;

        return null;
    }

    private static string? Named(IObjectCreationOperation creation, string property)
    {
        if (creation.Initializer is null)
            return null;

        foreach (var initializer in creation.Initializer.Initializers)
            if (initializer is ISimpleAssignmentOperation
                {
                    Target: IPropertyReferenceOperation { Property.Name: var name }, Value.ConstantValue: var value
                }
                && name == property)
                return value is { HasValue: true, Value: string text } ? text : null;

        return null;
    }

    /// <summary>
    ///     The FP rule id that a check id names: the compiler reads the part before an optional <c>:</c> and a title,
    ///     and compares it case-sensitively.
    /// </summary>
    private static string? RuleIdOf(string? checkId)
    {
        if (checkId is null)
            return null;

        var separator = checkId.IndexOf(':');
        var id = separator < 0 ? checkId : checkId.Substring(0, separator);
        return IsRuleId(id) ? id : null;
    }

    /// <summary>True for <c>FP</c> followed by four digits, the form of every rule id in the catalog.</summary>
    private static bool IsRuleId(string id)
    {
        if (id.Length != 6 || !id.StartsWith("FP", StringComparison.Ordinal))
            return false;

        for (var index = 2; index < id.Length; index++)
            if (id[index] is < '0' or > '9')
                return false;

        return true;
    }

    /// <summary>
    ///     The core types declared in the compilation's source, and what an assembly-level suppression reaches. The
    ///     compiler applies a suppression without a target to the whole compilation when its scope is empty or
    ///     <c>module</c>. It reads a target under the scope <c>member</c>, <c>type</c>, <c>namespace</c> or
    ///     <c>namespaceanddescendants</c>, and a <c>~</c> documentation id there names its symbol whatever the scope
    ///     says; a target under another scope or without one suppresses nothing (CompilerSwitchTests, Roslyn 5.12.0).
    /// </summary>
    private sealed class CoreDeclarations(Compilation compilation)
    {
        private readonly Lazy<bool> _declaresCore =
            new(() => HoldsCore(compilation.Assembly.GlobalNamespace, compilation.Assembly));

        public bool Reaches(string? scope, string? target)
        {
            var kind = scope?.ToLowerInvariant();
            if (target is null)
                return kind is null or "" or "module" && _declaresCore.Value;

            if (kind is not ("member" or "type" or "namespace" or "namespaceanddescendants"))
                return false;

            // The compiler also resolves a target in the legacy format (Namespace.Type.#Member); this reads only
            // documentation comment ids, so a legacy target counts wherever the compilation declares a core type.
            if (!target.StartsWith("~", StringComparison.Ordinal))
                return _declaresCore.Value;

            var assembly = compilation.Assembly;
            foreach (var symbol in DocumentationCommentId.GetSymbolsForDeclarationId(target.Substring(1), compilation))
                if (symbol switch
                    {
                        INamespaceSymbol @namespace => SourcePart(@namespace, assembly) is { } part
                                                       && HoldsCore(part, assembly),
                        INamedTypeSymbol type => HoldsCore(type, assembly),
                        _ => IsSourceCore(symbol, assembly)
                    })
                    return true;

            return false;
        }

        /// <summary>The part of a merged namespace that the compilation's own assembly declares.</summary>
        private static INamespaceSymbol? SourcePart(INamespaceSymbol @namespace, IAssemblySymbol assembly)
        {
            foreach (var part in @namespace.ConstituentNamespaces)
                if (SymbolEqualityComparer.Default.Equals(part.ContainingAssembly, assembly))
                    return part;

            return null;
        }

        private static bool IsSourceCore(ISymbol symbol, IAssemblySymbol assembly)
        {
            return SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, assembly)
                   && CoreScope.IsInCore(symbol);
        }

        /// <summary>True when <paramref name="container" />, or a type declared in it at any depth, is a source core type.</summary>
        private static bool HoldsCore(INamespaceOrTypeSymbol container, IAssemblySymbol assembly)
        {
            if (container is INamedTypeSymbol type && IsSourceCore(type, assembly))
                return true;

            if (container is INamespaceSymbol @namespace)
                foreach (var nested in @namespace.GetNamespaceMembers())
                    if (HoldsCore(nested, assembly))
                        return true;

            foreach (var nested in container.GetTypeMembers())
                if (HoldsCore(nested, assembly))
                    return true;

            return false;
        }
    }
}
