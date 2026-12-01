using System;
using System.Collections.Immutable;
using ancplua_fprog.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog.Rules;

/// <summary>
///     Reports uses of partial members and operations in the functional core: members whose row in the member table
///     is <c>partial</c>, dictionary and positional reads, division and remainder, and downcasts.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Fp0302PartialMemberAnalyzer : DiagnosticAnalyzer
{
    private const string CastInstead = "a type pattern such as value is Derived derived";

    private const string KeyInstead = "TryGetValue(key, out var value)";

    private const string PositionInstead = "a list pattern, or check the index against Length or Count first";

    private const string DivisionInstead = "check that the divisor is not 0 first";

    private static readonly DiagnosticDescriptor Rule = FpDescriptors.Functional(
        "FP0302",
        "Use total operations in the functional core",
        "'{0}' fails for some inputs; instead of '{0}': {1}. Return the failure as Fprog.Option<T> or Fprog.Result<T, TError> (which the package compiles into the project that defines FPROG_TYPES) rather than a stand-in value such as 0, \"\" or an empty collection, and fail the whole result when a batch operation previously threw on any bad element.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze,
            OperationKind.Invocation, OperationKind.MethodReference, OperationKind.ObjectCreation, OperationKind.PropertyReference,
            OperationKind.FieldReference, OperationKind.ArrayElementReference, OperationKind.ImplicitIndexerReference,
            OperationKind.BinaryOperator, OperationKind.UnaryOperator, OperationKind.Increment, OperationKind.Decrement,
            OperationKind.CompoundAssignment, OperationKind.Conversion);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        if (!CoreScope.IsInCore(context.ContainingSymbol))
            return;

        // The operation forms first: they also cover arrays, built-in operators and casts, which are no members.
        switch (context.Operation)
        {
            case IArrayElementReferenceOperation array:
                AnalyzePosition(context, array.ArrayReference, array.Indices);
                return;
            case IImplicitIndexerReferenceOperation indexer when IsPositionalType(indexer.IndexerSymbol.ContainingType):
                AnalyzePosition(context, indexer.Instance, [indexer.Argument]);
                return;
            case IPropertyReferenceOperation reference when IsKeyOrPositionIndexer(reference.Property):
                AnalyzeIndexer(context, reference);
                return;
            case IBinaryOperation { Syntax: BinaryExpressionSyntax syntax } binary
                when IsDivision(binary.OperatorKind, binary.LeftOperand, binary.RightOperand):
                AnalyzeDivision(context, binary.RightOperand, syntax.OperatorToken);
                return;
            case ICompoundAssignmentOperation { Syntax: AssignmentExpressionSyntax syntax } compound
                when IsDivision(compound.OperatorKind, compound.Target, compound.Value):
                AnalyzeDivision(context, compound.Value, syntax.OperatorToken);
                return;
            case IConversionOperation
                {
                    IsImplicit: false,
                    Syntax: CastExpressionSyntax cast,
                    Operand.Type: INamedTypeSymbol { SpecialType: not SpecialType.System_Object } source,
                    Type: INamedTypeSymbol destination
                } when IsPartialCast(context.Compilation, source, destination):
                Report(context, cast.GetLocation(), "cast", CastInstead);
                return;
        }

        // Every other member of a Pure type: its row in the member table.
        foreach (var use in MemberUses.Of(context.Operation))
        {
            if (!use.Row.Is(MemberClasses.Partial)
                || use.Row.Precondition is { } precondition && PartialUseGuards.GuardsPrecondition(use, precondition))
                continue;

            Report(context, use.Location, use.Name, use.Row.Instead);
            return;
        }
    }

    private static bool IsDivision(BinaryOperatorKind kind, IOperation left, IOperation divisor)
    {
        return kind is BinaryOperatorKind.Divide or BinaryOperatorKind.Remainder
               && SystemTypes.HasIntegerDivision(left.Type) && SystemTypes.HasIntegerDivision(divisor.Type);
    }

    private static bool IsKeyOrPositionIndexer(IPropertySymbol property)
    {
        var definition = property.OriginalDefinition;
        return definition is { IsIndexer: true, Parameters.Length: 1 }
               && (IsDictionaryIndexer(definition.ContainingType, definition.Parameters[0].Type)
                   || IsPositionalType(definition.ContainingType) && IsPositionIndex(property.Parameters[0].Type));
    }

    private static void AnalyzeIndexer(OperationAnalysisContext context, IPropertyReferenceOperation reference)
    {
        var definition = reference.Property.OriginalDefinition;
        if (IsDictionaryIndexer(definition.ContainingType, definition.Parameters[0].Type))
        {
            if (!WriteOnlyTarget(reference))
                Report(context, MemberSyntax.ElementAccessLocation(reference.Syntax), "this[]", KeyInstead);

            return;
        }

        if (reference.Arguments.Length == 1)
            AnalyzePosition(context, reference.Instance, [reference.Arguments[0].Value]);
    }

    private static void AnalyzePosition(OperationAnalysisContext context, IOperation? collection, ImmutableArray<IOperation> indices)
    {
        var use = context.Operation;
        if (!WriteOnlyTarget(use) && !PartialUseGuards.GuardsPosition(use, collection, indices))
            Report(context, MemberSyntax.ElementAccessLocation(use.Syntax), "this[]", PositionInstead);
    }

    private static bool IsDictionaryIndexer(INamedTypeSymbol type, ITypeSymbol keyType)
    {
        if (!IsInSystemCollections(type))
            return false;

        if (IsDictionaryInterfaceWithKey(type, keyType))
            return true;

        foreach (var @interface in type.AllInterfaces)
            if (IsDictionaryInterfaceWithKey(@interface, keyType))
                return true;

        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
            if (current is
                {
                    ContainingType: null,
                    MetadataName: "KeyedCollection`2",
                    ContainingNamespace: { Name: "ObjectModel", ContainingNamespace: { Name: "Collections" } collections }
                }
                && SystemTypes.IsSystemNamespace(collections.ContainingNamespace)
                && SymbolEqualityComparer.Default.Equals(keyType, current.TypeArguments[0]))
                return true;

        return false;
    }

    private static bool IsDictionaryInterfaceWithKey(INamedTypeSymbol type, ITypeSymbol keyType)
    {
        return type is
               {
                   ContainingType: null,
                   MetadataName: "IDictionary`2" or "IReadOnlyDictionary`2",
                   ContainingNamespace: { Name: "Generic", ContainingNamespace: { Name: "Collections" } collections }
               }
               && SystemTypes.IsSystemNamespace(collections.ContainingNamespace)
               && SymbolEqualityComparer.Default.Equals(keyType, type.TypeArguments[0]);
    }

    private static bool IsPositionalType(ITypeSymbol? type)
    {
        return type is IArrayTypeSymbol || type?.SpecialType == SpecialType.System_String
               || (type is INamedTypeSymbol named && (IsInSystemCollections(named)
                   || IsSystemType(named, "Span`1") || IsSystemType(named, "ReadOnlySpan`1")));
    }

    private static bool IsPositionIndex(ITypeSymbol type)
    {
        return type.SpecialType == SpecialType.System_Int32 || IsSystemType(type, "Index") || IsSystemType(type, "Range");
    }

    private static bool IsInSystemCollections(INamedTypeSymbol type)
    {
        for (var ns = type.ContainingNamespace; ns is { IsGlobalNamespace: false }; ns = ns.ContainingNamespace)
            if (ns.Name == "Collections" && SystemTypes.IsSystemNamespace(ns.ContainingNamespace))
                return true;

        return false;
    }

    private static bool IsSystemType(ITypeSymbol type, string metadataName)
    {
        return type.ContainingType is null && type.MetadataName == metadataName && SystemTypes.IsSystemNamespace(type.ContainingNamespace);
    }

    private static void AnalyzeDivision(OperationAnalysisContext context, IOperation divisor, SyntaxToken token)
    {
        if (!IsKnownNonzero(divisor) && !PartialUseGuards.GuardsDivisor(context.Operation, divisor))
            Report(context, token.GetLocation(), token.ValueText, DivisionInstead);
    }

    private static bool IsKnownNonzero(IOperation value)
    {
        while (true)
        {
            if (value.ConstantValue is { HasValue: true, Value: var constant })
            {
                return constant switch
                {
                    IntPtr signed => signed != IntPtr.Zero,
                    UIntPtr unsigned => unsigned != UIntPtr.Zero,
                    (sbyte)0 or (byte)0 or (short)0 or (ushort)0 or 0 or 0U or 0L or 0UL or 0m or '\0' => false,
                    _ => true
                };
            }

            if (value is not IConversionOperation { Operand: { Type: { } operandType } operand } conversion)
                return false;

            var wrapsInNullable = conversion.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                                  && SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], operandType);
            var widensToWideInteger = SystemTypes.IsWideInteger(conversion.Type) && conversion.Conversion.IsImplicit
                                                                                 && SystemTypes.HasIntegerDivision(operandType);
            if (!wrapsInNullable && !widensToWideInteger)
                return false;

            value = operand;
        }
    }

    private static bool IsPartialCast(Compilation compilation, ITypeSymbol source, ITypeSymbol destination)
    {
        return compilation.ClassifyConversion(source, destination) is { IsExplicit: true, IsReference: true } or { IsUnboxing: true };
    }

    private static bool WriteOnlyTarget(IOperation reference)
    {
        if (reference.Parent is ISimpleAssignmentOperation simple)
            return simple.Target == reference;

        if (reference.Parent is IArgumentOperation { Parameter.RefKind: RefKind.Out })
            return true;

        var current = reference;
        while (current.Parent is ITupleOperation tuple)
            current = tuple;

        return current != reference
               && current.Parent is IDeconstructionAssignmentOperation deconstruction
               && deconstruction.Target == current;
    }

    private static void Report(OperationAnalysisContext context, Location location, string member, string instead)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, member, instead));
    }
}
