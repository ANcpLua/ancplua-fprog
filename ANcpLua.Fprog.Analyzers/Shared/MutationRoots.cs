using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog.Shared;

/// <summary>Resolves writes and the local aliases they reach within one operation block.</summary>
internal sealed class MutationRoots(
    LocalAliases aliases, MutationOwner owner, ISymbol containingSymbol, ImmutableArray<IOperation> blocks,
    CancellationToken cancellationToken)
{
    private readonly object _gate = new();
    private Dictionary<ISymbol, List<IOperation?>>? _constructionValues;
    private HashSet<ISymbol>? _constructing;
    private Dictionary<LocalRead, Match>? _resolved;
    private Dictionary<ILocalSymbol, bool>? _acyclicLocals;
    private Dictionary<IOperation, bool>? _acyclicValues;
    private HashSet<LocalRead>? _active;

    // A cycle can preserve an alias, provided an assignment in the cycle establishes a root and
    // no assignment leaves it. A root in construction is also a known source, exempt from reporting.
    public readonly struct Match(ISymbol? symbol, int start)
    {
        public ISymbol? Symbol { get; } = symbol;
        public int Start { get; } = start;
        public bool Known { get; } = true;

        public Match Include(Match alternative)
        {
            return Symbol is not null || !alternative.Known ? this : alternative;
        }
    }

    public Match Value(IOperation value)
    {
        lock (_gate)
            return Trace(value, value.Syntax.SpanStart, false, [], true);
    }

    public Match Target(IOperation target, bool rebind)
    {
        // Changing only the parameter's own slot is covered by the signature rule for ref or out.
        if (target is IParameterReferenceOperation || (rebind && (owner == MutationOwner.Field || target is ILocalReferenceOperation)))
            return default;

        // this = ..., or ref this handed to a call, replaces a struct after its construction.
        if (target is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type: { IsValueType: true } self })
            return owner == MutationOwner.Field && !BuildsInstance(self) ? new Match(self, target.Syntax.SpanStart) : default;

        lock (_gate)
            return Storage(target, target.Syntax.SpanStart, true, rebind);
    }

    public Match Event(IOperation target)
    {
        if (target is IEventReferenceOperation evt
            && owner == MutationOwner.Field && IsOwnMember(evt.Event, evt.Instance))
            return FieldMatch(evt.Event, target.Syntax.SpanStart);

        return Target(target, false);
    }

    private Match Storage(IOperation? target, int start, bool widen, bool rebind = false)
    {
        return target switch
        {
            ILocalReferenceOperation { Local.IsRef: true } local => ReadLocal(local.Local, start, false, [], true),
            IParameterReferenceOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } parameter
                when owner == MutationOwner.Parameter => new Match(parameter.Parameter, start),
            IConditionalOperation { IsRef: true } conditional =>
                Storage(conditional.WhenTrue, start, widen, rebind)
                    .Include(Storage(conditional.WhenFalse, start, widen, rebind)),
            IParenthesizedOperation parentheses => Storage(parentheses.Operand, start, widen, rebind),
            IInvocationOperation invocation when invocation.TargetMethod.RefKind != RefKind.None =>
                Trace(Mutators.CallReceiver(invocation), start, true, [], widen),
            // Replacing the target's slot does not follow the reference that was in that slot.
            _ => target is null ? default : Trace(ReceiverOfRead(target), start, !rebind && ReturnsByRef(target), [], widen)
        };
    }

    private Match Trace(IOperation? value, int start, bool shared, ImmutableArray<LocalAliases.Read> reads, bool widen)
    {
        while (value is not null)
        {
            switch (value)
            {
                case ILocalReferenceOperation local:
                    return ReadLocal(local.Local, start, shared, reads, false);
                case IConversionOperation tuples when IsTupleConversion(tuples) && !KeepsSelectedElement(tuples, reads):
                    return default;
                case IParenthesizedOperation or IConversionOperation or IConditionalAccessOperation:
                    value = ValueSource(value);
                    continue;
                case IConditionalOperation conditional:
                    return Trace(conditional.WhenTrue, start, shared, reads, widen)
                        .Include(Trace(conditional.WhenFalse, start, shared, reads, widen));
                case ICoalesceOperation coalesce:
                    return Trace(coalesce.Value, start, shared, reads, widen)
                        .Include(Trace(coalesce.WhenNull, start, shared, reads, widen));
                case ISwitchExpressionOperation expression:
                    var result = default(Match);
                    foreach (var arm in expression.Arms)
                    {
                        result = result.Include(Trace(arm.Value, start, shared, reads, widen));
                        if (result.Symbol is not null)
                            break;
                    }

                    return result;
                case ITupleOperation tuple when !reads.IsEmpty && reads[0].TupleIndex >= 0
                                                && reads[0].TupleIndex < tuple.Elements.Length:
                    value = tuple.Elements[reads[0].TupleIndex];
                    reads = reads.RemoveAt(0);
                    continue;
                case IConditionalAccessInstanceOperation instance:
                    if (EnclosingAccess(instance) is not { } enclosing)
                        return default;

                    if (widen)
                        start = Math.Min(start, enclosing.Syntax.SpanStart);
                    value = enclosing.Operation;
                    continue;
            }

            shared |= SharesStorage(value.Type) || ReturnsByRef(value);
            switch (value)
            {
                case IParameterReferenceOperation { Parameter: var parameter }:
                    return owner == MutationOwner.Parameter
                           && !Mutators.IsPrintMembersParameter(parameter)
                           && (shared || SharesProjectedValue(reads) || parameter.RefKind is RefKind.Ref or RefKind.Out)
                        ? new Match(parameter, start) : default;
                case IFieldReferenceOperation field
                    when IsOwnMember(field.Field, field.Instance) && IsConstruction(field.Field):
                    return Constructed(field.Field, start, shared, reads, widen);
                case IPropertyReferenceOperation property
                    when IsOwnMember(property.Property, property.Instance) && HasBackingField(property.Property)
                        && IsConstruction(property.Property):
                    return Constructed(property.Property, start, shared, reads, widen);
                case IFieldReferenceOperation field
                    when owner == MutationOwner.Field && IsOwnMember(field.Field, field.Instance):
                    return shared || SharesProjectedValue(reads) ? new Match(field.Field, start) : default;
                case IPropertyReferenceOperation property
                    when owner == MutationOwner.Field && IsOwnMember(property.Property, property.Instance)
                        && HasBackingField(property.Property):
                    return shared || SharesProjectedValue(reads) ? new Match(property.Property, start) : default;
                case IFieldReferenceOperation { Instance: { } instance } field
                    when LocalAliases.GetTupleIndex(field.Field) is >= 0 and var tupleIndex:
                    reads = reads.Insert(0, new LocalAliases.Read(field.Type, tupleIndex));
                    value = instance;
                    continue;
                default:
                    value = ValueSource(value);
                    continue;
            }
        }

        return default;
    }

    private Match ReadLocal(ILocalSymbol local, int start, bool shared, ImmutableArray<LocalAliases.Read> reads, bool storage)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // A by-value copy has its own slots. A reference or view carried by the copy can still reach the source.
        if (!local.IsRef && !shared && !SharesStorage(local.Type) && !SharesProjectedValue(reads))
            return default;

        reads = Pending(local.Type, reads);
        if (!IsAcyclic(local))
            return ReadCyclicLocal(local, start, shared, reads, storage);

        var read = new LocalRead(local, shared, reads, storage);
        var resolved = _resolved ??= [];
        if (!resolved.TryGetValue(read, out var match))
        {
            // An assignment cannot widen the write's span. Only its origin is shared between writes.
            match = TraceAssignments(local, 0, shared, reads, storage);
            resolved.Add(read, match);
        }

        return match.Known ? new Match(match.Symbol, start) : default;
    }

    private Match ReadCyclicLocal(
        ILocalSymbol local, int start, bool shared, ImmutableArray<LocalAliases.Read> reads, bool storage)
    {
        // The same local read through another projection is another question: one slot of a tuple can
        // keep its alias around a cycle while the other slot is replaced by a fresh value.
        var read = new LocalRead(local, shared, reads, storage);
        var active = _active ??= [];
        if (!active.Add(read))
            return new Match(null, start);

        try
        {
            return TraceAssignments(local, start, shared, reads, storage);
        }
        finally
        {
            active.Remove(read);
        }
    }

    private Match TraceAssignments(
        ILocalSymbol local, int start, bool shared, ImmutableArray<LocalAliases.Read> reads, bool storage)
    {
        var result = default(Match);
        foreach (var assignment in aliases.AssignmentsIncludingSlots(local))
        {
            if (!assignment.TrySelect(reads, out var remaining))
                continue;

            var source = assignment.Source;
            var part = storage && source.Reads.IsDefaultOrEmpty
                ? Storage(source.Value, start, false)
                : Trace(source.Value, start, shared,
                    source.Reads.IsDefaultOrEmpty ? remaining : source.Reads.AddRange(remaining), false);
            if (!part.Known)
                return default;

            result = result.Include(part);
        }

        return result;
    }

    // Around a cycle, a tuple field of an object in a slot can otherwise keep extending the path.
    // Only ordinals belonging to the local's tuple shape select parts of its assigned values. Beyond
    // that shape the read matters only through whether it crosses shared storage.
    private static ImmutableArray<LocalAliases.Read> Pending(ITypeSymbol? type, ImmutableArray<LocalAliases.Read> reads)
    {
        var rest = 0;
        while (rest < reads.Length && reads[rest].TupleIndex is >= 0 and var index
               && UnderlyingValue(type) is INamedTypeSymbol { IsTupleType: true } tuple
               && index < tuple.TupleElements.Length)
        {
            type = tuple.TupleElements[index].Type;
            rest++;
        }

        if (rest == reads.Length || (rest == reads.Length - 1 && reads[rest].TupleIndex < 0))
            return reads;

        var kept = reads[rest];
        for (var index = rest + 1; index < reads.Length && !SharesStorage(kept.Type); index++)
            kept = reads[index];

        return reads.RemoveRange(rest, reads.Length - rest).Add(new LocalAliases.Read(kept.Type, -1));
    }

    // Classify the dependency graph before resolving a read. The same local can be reached with a
    // different projection while it is active, so independence has to hold for all its reads.
    private bool IsAcyclic(ILocalSymbol local)
    {
        var known = _acyclicLocals ??= new Dictionary<ILocalSymbol, bool>(SymbolEqualityComparer.Default);
        if (known.TryGetValue(local, out var acyclic))
            return acyclic;

        known.Add(local, false);
        foreach (var assignment in aliases.AssignmentsIncludingSlots(local))
            if (!IsAcyclic(assignment.Source.Value))
                return false;

        known[local] = true;
        return true;
    }

    private bool IsAcyclic(IOperation? value)
    {
        if (value is null)
            return true;

        cancellationToken.ThrowIfCancellationRequested();
        var known = _acyclicValues ??= [];
        if (known.TryGetValue(value, out var acyclic))
            return acyclic;

        known.Add(value, false);
        acyclic = value switch
        {
            ILocalReferenceOperation local => IsAcyclic(local.Local),
            IConditionalOperation conditional => IsAcyclic(conditional.WhenTrue) && IsAcyclic(conditional.WhenFalse),
            ICoalesceOperation coalesce => IsAcyclic(coalesce.Value) && IsAcyclic(coalesce.WhenNull),
            ISwitchExpressionOperation expression => expression.Arms.All(arm => IsAcyclic(arm.Value)),
            ITupleOperation tuple => tuple.Elements.All(IsAcyclic),
            IInvocationOperation invocation when invocation.TargetMethod.RefKind != RefKind.None =>
                IsAcyclic(Mutators.CallReceiver(invocation)) && IsAcyclic(ValueSource(invocation)),
            _ => IsAcyclic(ValueSource(value))
        };
        known[value] = acyclic;
        return acyclic;
    }

    private readonly struct LocalRead(
        ILocalSymbol local, bool shared, ImmutableArray<LocalAliases.Read> reads, bool storage) : IEquatable<LocalRead>
    {
        private readonly ILocalSymbol _local = local;
        private readonly bool _shared = shared;
        private readonly ImmutableArray<LocalAliases.Read> _reads = reads;
        private readonly bool _storage = storage;

        public bool Equals(LocalRead other)
        {
            if (_shared != other._shared || _storage != other._storage || _reads.Length != other._reads.Length
                || !SymbolEqualityComparer.Default.Equals(_local, other._local))
                return false;

            // A pending read matters through its tuple index and through whether it shares storage.
            for (var index = 0; index < _reads.Length; index++)
                if (_reads[index].TupleIndex != other._reads[index].TupleIndex
                    || SharesStorage(_reads[index].Type) != SharesStorage(other._reads[index].Type))
                    return false;

            return true;
        }

        public override bool Equals(object? obj) => obj is LocalRead other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = SymbolEqualityComparer.Default.GetHashCode(_local);
                hash = hash * 31 + _shared.GetHashCode();
                hash = hash * 31 + _storage.GetHashCode();
                foreach (var read in _reads)
                {
                    hash = hash * 31 + read.TupleIndex;
                    hash = hash * 31 + SharesStorage(read.Type).GetHashCode();
                }

                return hash;
            }
        }
    }

    private static bool SharesStorage(ITypeSymbol? type)
    {
        return Mutators.MayBeReference(type) || Mutators.IsView(type) || Mutators.IsSystemType(type, "ArraySegment", 1);
    }

    private static bool SharesProjectedValue(ImmutableArray<LocalAliases.Read> reads)
    {
        foreach (var read in reads)
            if (SharesStorage(read.Type))
                return true;

        return false;
    }

    private static bool IsPreservingConversion(IConversionOperation conversion)
    {
        if (conversion.Conversion.IsIdentity || conversion.Conversion.IsReference)
            return true;

        // A target-typed conditional or switch expression hands on the value of one of its branches.
        if (conversion.GetConversion() is { IsConditionalExpression: true } or { IsSwitchExpression: true })
            return true;

        // Wrapping a struct in Nullable<T>, or unwrapping it, copies the struct with the references it carries.
        if (conversion.Conversion is { IsNullable: true, IsUserDefined: false }
            && SymbolEqualityComparer.Default.Equals(
                UnderlyingValue(conversion.Type), UnderlyingValue(conversion.Operand.Type)))
            return true;

        return Mutators.IsView(conversion.Type)
               && (conversion.OperatorMethod is null || Mutators.IsView(conversion.OperatorMethod.ContainingType))
               && (Mutators.IsView(conversion.Operand.Type) || conversion.Operand.Type is IArrayTypeSymbol
                   || conversion.Operand.Type?.SpecialType == SpecialType.System_String
                   || Mutators.IsSystemType(conversion.Operand.Type, "ArraySegment", 1));
    }

    private static ITypeSymbol? UnderlyingValue(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            ? nullable.TypeArguments[0]
            : type;
    }

    private static bool IsTupleConversion(IConversionOperation conversion)
    {
        return conversion.GetConversion() is { IsTupleConversion: true } or { IsTupleLiteralConversion: true };
    }

    // A tuple conversion converts element by element. A tuple literal shows each element's conversion as an
    // operation of its own. For any other tuple value, the element that the pending reads select keeps its
    // reference when its own conversion is an identity or reference conversion.
    private static bool KeepsSelectedElement(IConversionOperation conversion, ImmutableArray<LocalAliases.Read> reads)
    {
        if (conversion.Operand is ITupleOperation)
            return true;

        return conversion.SemanticModel?.Compilation is { } compilation
               && conversion.Operand.Type is { } source && conversion.Type is { } target
               && KeepsElement(compilation, source, target, reads, 0);
    }

    private static bool KeepsElement(
        Compilation compilation, ITypeSymbol source, ITypeSymbol target, ImmutableArray<LocalAliases.Read> reads, int position)
    {
        if (compilation.ClassifyConversion(source, target) is { IsIdentity: true } or { IsReference: true })
            return true;

        return position < reads.Length && reads[position].TupleIndex is >= 0 and var index
               && source is INamedTypeSymbol { IsTupleType: true } from && target is INamedTypeSymbol { IsTupleType: true } to
               && index < from.TupleElements.Length && index < to.TupleElements.Length
               && KeepsElement(compilation, from.TupleElements[index].Type, to.TupleElements[index].Type, reads, position + 1);
    }

    // Also the operations that IsAcyclic follows, so it must name every conversion that Trace passes.
    private static IOperation? ValueSource(IOperation value)
    {
        return value switch
        {
            IParenthesizedOperation parentheses => parentheses.Operand,
            IConversionOperation conversion when IsPreservingConversion(conversion) || IsTupleConversion(conversion)
                => conversion.Operand,
            IConditionalAccessOperation access => access.WhenNotNull,
            IConditionalAccessInstanceOperation instance => EnclosingAccess(instance)?.Operation,
            IInvocationOperation invocation => Mutators.ViewReceiver(invocation)
                                               ?? Mutators.ElementReceiver(invocation, invocation.Type),
            IObjectCreationOperation creation => Mutators.WrappedStorage(creation),
            _ => ReceiverOfRead(value)
        };
    }

    private static IOperation? ReceiverOfRead(IOperation operation)
    {
        return operation switch
        {
            IFieldReferenceOperation field => field.Instance,
            IEventReferenceOperation evt => evt.Instance,
            IPropertyReferenceOperation property when PreservesStorage(property) => property.Instance,
            IArrayElementReferenceOperation element when !IsArraySlice(element) => element.ArrayReference,
            IImplicitIndexerReferenceOperation indexer when !IsRange(indexer.Argument) || Mutators.IsView(indexer.Type) =>
                indexer.Instance,
            IInlineArrayAccessOperation inlineArray => inlineArray.Instance,
            IDynamicMemberReferenceOperation dynamicMember => dynamicMember.Instance,
            IDynamicIndexerAccessOperation dynamicIndexer => dynamicIndexer.Operation,
            _ => null
        };
    }

    private static bool PreservesStorage(IPropertyReferenceOperation property)
    {
        if (Mutators.IsView(property.Type))
            return true;

        foreach (var argument in property.Arguments)
            if (IsRange(argument.Value))
                return false;

        return true;
    }

    private static bool IsArraySlice(IArrayElementReferenceOperation element)
    {
        return element.Indices.Length == 1 && IsRange(element.Indices[0]);
    }

    private static bool IsRange(IOperation index) => Mutators.IsSystemType(index.Type, "Range");

    private static bool ReturnsByRef(IOperation operation)
    {
        return operation switch
        {
            IFieldReferenceOperation field => field.Field.RefKind != RefKind.None,
            IPropertyReferenceOperation property => property.Property.RefKind != RefKind.None,
            IImplicitIndexerReferenceOperation { IndexerSymbol: IPropertySymbol property } => property.RefKind != RefKind.None,
            IImplicitIndexerReferenceOperation { IndexerSymbol: IMethodSymbol method } => method.RefKind != RefKind.None,
            _ => false
        };
    }

    private static IConditionalAccessOperation? EnclosingAccess(IOperation instance)
    {
        var previous = instance;
        for (var current = instance.Parent; current is not null; current = current.Parent)
        {
            if (current is IConditionalAccessOperation access && access.WhenNotNull == previous)
                return access;

            previous = current;
        }

        return null;
    }

    private static bool IsOwnMember(ISymbol member, IOperation? instance)
    {
        while (instance is IConversionOperation conversion && IsPreservingConversion(conversion))
            instance = conversion.Operand;

        return member.IsStatic
               || instance is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance };
    }

    private static bool HasBackingField(IPropertySymbol property)
    {
        if (property.IsIndexer || !CoreScope.IsDeclaredInSource(property))
            return false;

        foreach (var member in property.ContainingType.GetMembers("<" + property.Name + ">k__BackingField"))
            if (member is IFieldSymbol field && SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property))
                return true;

        return false;
    }

    private Match FieldMatch(ISymbol field, int start)
    {
        return new Match(IsConstruction(field) ? null : field, start);
    }

    /// <summary>
    ///     A write through an own field during construction reaches what the construction stored there: storage it
    ///     created is its own, a parameter's storage belongs to the caller (FP0104), and storage read from another
    ///     field or a static member was there before (FP0105).
    /// </summary>
    private Match Constructed(ISymbol member, int start, bool shared, ImmutableArray<LocalAliases.Read> reads, bool widen)
    {
        if (owner == MutationOwner.Field && !shared && !SharesProjectedValue(reads))
            return default;

        var construction = owner == MutationOwner.Field ? new Match(null, start) : default;
        var active = _constructing ??= new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        if (!active.Add(member.OriginalDefinition))
            return construction;

        try
        {
            var result = default(Match);
            foreach (var value in ConstructionValues(member))
                if (value is not null)
                    result = result.Include(Trace(value, start, shared, reads, widen));

            return result.Symbol is { } root ? new Match(root, start) : construction;
        }
        finally
        {
            active.Remove(member.OriginalDefinition);
        }
    }

    // The values the construction scope assigns to an own field or automatic property, and its initializer.
    // A value written in another form, such as a compound assignment, is null; it holds no reference from elsewhere.
    private IEnumerable<IOperation?> ConstructionValues(ISymbol member)
    {
        var assigned = _constructionValues ??= CollectConstructionValues();
        if (assigned.TryGetValue(member.OriginalDefinition, out var values))
            foreach (var value in values)
                yield return value;

        if (Initializer(member) is { } initializer)
            yield return initializer;
    }

    private Dictionary<ISymbol, List<IOperation?>> CollectConstructionValues()
    {
        var values = new Dictionary<ISymbol, List<IOperation?>>(SymbolEqualityComparer.Default);
        foreach (var block in blocks)
            foreach (var operation in block.DescendantsAndSelf())
            {
                cancellationToken.ThrowIfCancellationRequested();
                switch (operation)
                {
                    case ISimpleAssignmentOperation { IsRef: false } simple:
                        Add(simple.Target, simple.Value);
                        break;
                    case ICoalesceAssignmentOperation coalesce:
                        Add(coalesce.Target, coalesce.Value);
                        break;
                    case IAssignmentOperation other:
                        foreach (var leaf in other.Target.DescendantsAndSelf())
                            Add(leaf, null);
                        break;
                    case IIncrementOrDecrementOperation increment:
                        Add(increment.Target, null);
                        break;
                    case IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument:
                        Add(argument.Value, null);
                        break;
                }
            }

        return values;

        void Add(IOperation target, IOperation? value)
        {
            ISymbol? member = target switch
            {
                IFieldReferenceOperation field when IsOwnMember(field.Field, field.Instance) => field.Field,
                IPropertyReferenceOperation property when IsOwnMember(property.Property, property.Instance) => property.Property,
                _ => null
            };
            if (member is null)
                return;

            if (!values.TryGetValue(member.OriginalDefinition, out var list))
                values[member.OriginalDefinition] = list = [];

            list.Add(value);
        }
    }

    // The initializer of a field or automatic property, read from the tree of the block being analyzed.
    private IOperation? Initializer(ISymbol member)
    {
        foreach (var reference in member.DeclaringSyntaxReferences)
        {
            var value = reference.GetSyntax(cancellationToken) switch
            {
                VariableDeclaratorSyntax { Initializer.Value: var initializer } => initializer,
                PropertyDeclarationSyntax { Initializer.Value: var initializer } => initializer,
                _ => null
            };
            if (value is null)
                continue;

            foreach (var block in blocks)
                if (block.SemanticModel is { } model && model.SyntaxTree == value.SyntaxTree)
                    return model.GetOperation(value, cancellationToken);
        }

        return null;
    }

    // An instance constructor of the struct, or a lambda or local function inside one.
    private bool BuildsInstance(ITypeSymbol type)
    {
        var scope = containingSymbol;
        while (scope is IMethodSymbol { MethodKind: MethodKind.AnonymousFunction or MethodKind.LocalFunction })
            scope = scope.ContainingSymbol;

        return scope is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor
               && SymbolEqualityComparer.Default.Equals(constructor.ContainingType.OriginalDefinition, type.OriginalDefinition);
    }

    private bool IsConstruction(ISymbol field)
    {
        var scope = containingSymbol;
        while (scope is IMethodSymbol { MethodKind: MethodKind.AnonymousFunction or MethodKind.LocalFunction })
            scope = scope.ContainingSymbol;

        var building = scope switch
        {
            IMethodSymbol { MethodKind: MethodKind.StaticConstructor } => field.IsStatic,
            IMethodSymbol { MethodKind: MethodKind.Constructor } => !field.IsStatic,
            IFieldSymbol or IPropertySymbol or IEventSymbol => scope.IsStatic == field.IsStatic,
            _ => false
        };
        if (!building)
            return false;

        if (field.IsStatic)
            return SymbolEqualityComparer.Default.Equals(scope.ContainingType, field.ContainingType);

        for (var type = scope.ContainingType; type is not null; type = type.BaseType)
            if (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, field.ContainingType.OriginalDefinition))
                return true;

        return false;
    }
}
