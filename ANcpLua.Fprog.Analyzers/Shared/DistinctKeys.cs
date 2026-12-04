using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog.Shared;

/// <summary>
///     The fact <c>distinct(…)</c> of the precondition grammar (docs/model/purity.md, "The member table"): the keys that a
///     dictionary receives are constants that its key comparer tells apart, so no key arrives twice.
///     <list type="bullet">
///         <item>
///             <c>distinct(key)</c> on an <c>Add(key, value)</c>: the use is an element of a collection initializer
///             or a link of a chain of <c>Add</c> calls that starts at an empty dictionary, and its constant key differs
///             from every key added before it there.
///         </item>
///         <item>
///             <c>distinct(source, keySelector, comparer)</c> on a member that builds a dictionary from pairs: the
///             source is an array, a collection expression without spreads or a collection initializer, and the keys of
///             its elements are pairwise distinct constants. Without a selector the key is a pair's <c>Key</c> or a
///             tuple's first element; a selector returns its parameter or a member of it.
///         </item>
///     </list>
///     A known comparer decides equality: none, a null constant, <c>EqualityComparer&lt;T&gt;.Default</c>,
///     <c>Comparer&lt;T&gt;.Default</c>, <c>StringComparer.Ordinal</c> or <c>StringComparer.OrdinalIgnoreCase</c>. A sorted
///     dictionary orders text by the current culture by default, so its default comparer decides no text keys.
/// </summary>
internal static class DistinctKeys
{
    public static bool Holds(MemberUse use, ImmutableArray<string> arguments)
    {
        if (use.Member is not IMethodSymbol method || Parameter(method, arguments[0]) is not { } first)
            return false;

        IOperation? selector = null;
        IOperation? comparer = null;
        IParameterSymbol? selectorParameter = null;
        for (var index = 1; index < arguments.Length; index++)
        {
            if (Parameter(method, arguments[index]) is not { } parameter)
                return false;

            if (parameter.Type.TypeKind == TypeKind.Delegate)
            {
                selector = use.Argument(parameter.Name);
                selectorParameter = parameter;
            }
            else
                comparer = use.Argument(parameter.Name);
        }

        var sorted = IsSorted(method.ContainingType) || comparer?.Type is { } comparerType && IsComparerOfOrder(comparerType);
        if (first.OriginalDefinition.Type.TypeKind == TypeKind.TypeParameter)
            return AddsNewKey(use, method, first, sorted);

        var keyType = selectorParameter?.Type is INamedTypeSymbol { DelegateInvokeMethod.ReturnType: var selected }
            ? selected
            : PairKeyType(first.Type);
        if (keyType is null || Equality(sorted, comparer, keyType) is not { } equal
                            || use.Argument(first.Name) is not { } source || Elements(source) is not { Count: > 0 } elements)
            return false;

        var keys = new List<object>();
        foreach (var element in elements)
        {
            if (SelectedKey(element, selector) is not { } key || Constant(key, keyType) is not { } value || Contains(keys, value, equal))
                return false;

            keys.Add(value);
        }

        return true;
    }

    /// <summary>The key of this <c>Add</c> differs from every key added before it to the same empty dictionary.</summary>
    private static bool AddsNewKey(MemberUse use, IMethodSymbol method, IParameterSymbol keyParameter, bool sorted)
    {
        if (use.Operation is not IInvocationOperation invocation || Constant(use.Argument(keyParameter.Name), keyParameter.Type) is not { } key)
            return false;

        var earlier = new List<object>();
        IOperation? comparer;
        if (invocation.Parent is IObjectOrCollectionInitializerOperation { Parent: IObjectCreationOperation creation } initializer)
        {
            // A derived type can add entries or set a comparer in its constructor, so the created type is the one that
            // declares Add.
            if (!SameType(creation.Type, method.ContainingType) || !CreatesEmpty(creation.Arguments, out comparer))
                return false;

            foreach (var element in initializer.Initializers)
            {
                if (element == invocation)
                    break;

                if (KeyOf(element, method, keyParameter) is not { } value)
                    return false;

                earlier.Add(value);
            }
        }
        else
        {
            var receiver = invocation.Instance is null ? null : MemberFacts.Strip(invocation.Instance);
            while (receiver is IInvocationOperation previous
                   && SymbolEqualityComparer.Default.Equals(previous.TargetMethod.OriginalDefinition, method.OriginalDefinition))
            {
                if (KeyOf(previous, method, keyParameter) is not { } value)
                    return false;

                earlier.Add(value);
                receiver = previous.Instance is null ? null : MemberFacts.Strip(previous.Instance);
            }

            if (!IsEmptyStart(receiver, method.ContainingType, out comparer))
                return false;
        }

        return Equality(sorted, comparer, keyParameter.Type) is { } equal && !Contains(earlier, key, equal);
    }

    private static object? KeyOf(IOperation element, IMethodSymbol method, IParameterSymbol keyParameter)
    {
        if (element is not IInvocationOperation add
            || !SymbolEqualityComparer.Default.Equals(add.TargetMethod.OriginalDefinition, method.OriginalDefinition))
            return null;

        foreach (var argument in add.Arguments)
            if (argument.Parameter?.Ordinal == keyParameter.Ordinal)
                return Constant(argument.Value, keyParameter.Type);

        return null;
    }

    /// <summary>A creation that receives no entries: no arguments, a capacity, or a key comparer.</summary>
    private static bool CreatesEmpty(ImmutableArray<IArgumentOperation> arguments, out IOperation? comparer)
    {
        comparer = null;
        foreach (var argument in arguments)
        {
            if (argument.Parameter?.Type is not { } type)
                return false;

            if (type.SpecialType == SpecialType.System_Int32)
                continue;

            if (!IsComparerType(type))
                return false;

            comparer = argument.Value;
        }

        return true;
    }

    /// <summary><c>Empty</c> of the dictionary type, or a static <c>Create</c> of its factory without entries.</summary>
    private static bool IsEmptyStart(IOperation? start, INamedTypeSymbol dictionary, out IOperation? comparer)
    {
        comparer = null;
        switch (start)
        {
            case IFieldReferenceOperation { Instance: null, Field: { Name: "Empty" } field }:
                return SymbolEqualityComparer.Default.Equals(field.ContainingType.OriginalDefinition, dictionary.OriginalDefinition);
            case IPropertyReferenceOperation { Instance: null, Property: { Name: "Empty" } property }:
                return SymbolEqualityComparer.Default.Equals(property.ContainingType.OriginalDefinition, dictionary.OriginalDefinition);
            case IInvocationOperation { Instance: null, TargetMethod: { Name: "Create" } create } invocation
                when create.ContainingType.Name + "`2" == dictionary.OriginalDefinition.MetadataName
                     && SymbolEqualityComparer.Default.Equals(create.ContainingType.ContainingNamespace, dictionary.ContainingNamespace)
                     && SymbolEqualityComparer.Default.Equals(create.ReturnType.OriginalDefinition, dictionary.OriginalDefinition):
                foreach (var argument in invocation.Arguments)
                {
                    if (argument.Parameter?.Type is not { } type || !IsComparerType(type))
                        return false;

                    // Create(keyComparer, valueComparer): the first comparer orders or compares the keys.
                    comparer ??= argument.Value;
                }

                return true;
            default:
                return false;
        }
    }

    /// <summary>The pairs of a source: an array, a collection expression without spreads, or a collection initializer.</summary>
    private static IReadOnlyList<IOperation>? Elements(IOperation source)
    {
        if (FormatFacts.Elements(source) is { } elements)
            return elements;

        // A System collection keeps what its Add receives; a derived or other type can add, drop or repeat entries.
        if (MemberFacts.Strip(source) is not IObjectCreationOperation { Initializer: { } initializer, Type: { } created } creation
            || !SystemTypes.IsDeclaredInSystem(created) || !CreatesEmpty(creation.Arguments, out var comparer) || comparer is not null)
            return null;

        var values = new List<IOperation>();
        foreach (var element in initializer.Initializers)
        {
            if (element is not IInvocationOperation { Arguments.Length: 1 } add || !SameType(created, add.TargetMethod.ContainingType))
                return null;

            values.Add(add.Arguments[0].Value);
        }

        return values;
    }

    /// <summary>The key of one element, through the selector when there is one.</summary>
    private static IOperation? SelectedKey(IOperation element, IOperation? selector)
    {
        var value = MemberFacts.Strip(element);
        if (selector is null)
            return Member(value, null, 0);

        if (MemberFacts.Strip(selector) is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda }
            || lambda.Symbol.Parameters.Length != 1 || lambda.Body.Operations.Length != 1
            || lambda.Body.Operations[0] is not IReturnOperation { ReturnedValue: { } returned })
            return null;

        var parameter = lambda.Symbol.Parameters[0];
        switch (MemberFacts.Strip(returned))
        {
            case IParameterReferenceOperation reference when SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter):
                return value;
            case IFieldReferenceOperation { Instance: IParameterReferenceOperation reference, Field: var field }
                when SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter):
                return Member(value, null, TupleIndex(field));
            case IPropertyReferenceOperation { Instance: IParameterReferenceOperation reference, Property: { Parameters.IsEmpty: true } property }
                when SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter):
                return Member(value, property.Name, property.Name == "Key" ? 0 : -1);
            default:
                return null;
        }
    }

    /// <summary>
    ///     A part of a pair written in place: element <paramref name="position" /> of a tuple, the key of a
    ///     <c>KeyValuePair</c> built by its constructor or by <c>KeyValuePair.Create</c>, or the property
    ///     <paramref name="name" /> of an anonymous object.
    /// </summary>
    private static IOperation? Member(IOperation value, string? name, int position)
    {
        switch (value)
        {
            case ITupleOperation tuple when position >= 0 && position < tuple.Elements.Length:
                return tuple.Elements[position];
            case IObjectCreationOperation { Constructor: { } constructor } creation
                when position == 0 && SystemTypes.IsNamed(constructor.ContainingType, "System.Collections.Generic", "KeyValuePair", 2):
                return Argument(creation.Arguments, 0);
            case IInvocationOperation { Instance: null, TargetMethod: { Name: "Create" } create } invocation
                when position == 0 && SystemTypes.IsNamed(create.ContainingType, "System.Collections.Generic", "KeyValuePair"):
                return Argument(invocation.Arguments, 0);
            case IAnonymousObjectCreationOperation anonymous when name is not null:
                foreach (var initializer in anonymous.Initializers)
                    if (initializer is ISimpleAssignmentOperation { Target: IPropertyReferenceOperation { Property.Name: var assigned } } assignment
                        && assigned == name)
                        return assignment.Value;

                return null;
            default:
                return null;
        }
    }

    private static IOperation? Argument(ImmutableArray<IArgumentOperation> arguments, int ordinal)
    {
        foreach (var argument in arguments)
            if (argument.Parameter?.Ordinal == ordinal)
                return argument.Value;

        return null;
    }

    // Item1 is position 0; a named element stands for the ItemN field it names.
    private static int TupleIndex(IFieldSymbol field)
    {
        var name = (field.CorrespondingTupleField ?? field).Name;
        return name.StartsWith("Item", StringComparison.Ordinal) && int.TryParse(name.Substring(4), out var number) ? number - 1 : -1;
    }

    /// <summary>The key type of a parameter of type <c>IEnumerable&lt;KeyValuePair&lt;K, V&gt;&gt;</c> or of tuples.</summary>
    private static ITypeSymbol? PairKeyType(ITypeSymbol source)
    {
        return source is INamedTypeSymbol { TypeArguments: { Length: 1 } arguments }
               && arguments[0] is INamedTypeSymbol { TypeArguments: { Length: > 0 } parts }
            ? parts[0]
            : null;
    }

    /// <summary>
    ///     The constant a key expression holds once converted to the key type. A constant of another runtime type, such
    ///     as an <c>int</c> literal for a <c>long</c> key, is not compared, since equality differs across types.
    /// </summary>
    private static object? Constant(IOperation? key, ITypeSymbol keyType)
    {
        if (key is null)
            return null;

        var value = key;
        while (value is IConversionOperation conversion && !SymbolEqualityComparer.Default.Equals(conversion.Type, keyType)
                                                       && conversion.OperatorMethod is null)
            value = conversion.Operand;

        if (value.ConstantValue is not { HasValue: true, Value: { } constant })
            return null;

        var type = keyType.TypeKind == TypeKind.Enum ? (keyType as INamedTypeSymbol)?.EnumUnderlyingType : keyType;
        return type is not null && HasRuntimeType(constant, type.SpecialType) ? constant : null;
    }

    private static bool HasRuntimeType(object constant, SpecialType type)
    {
        return type switch
        {
            SpecialType.System_String => constant is string,
            SpecialType.System_Char => constant is char,
            SpecialType.System_Boolean => constant is bool,
            SpecialType.System_SByte => constant is sbyte,
            SpecialType.System_Byte => constant is byte,
            SpecialType.System_Int16 => constant is short,
            SpecialType.System_UInt16 => constant is ushort,
            SpecialType.System_Int32 => constant is int,
            SpecialType.System_UInt32 => constant is uint,
            SpecialType.System_Int64 => constant is long,
            SpecialType.System_UInt64 => constant is ulong,
            SpecialType.System_Single => constant is float,
            SpecialType.System_Double => constant is double,
            SpecialType.System_Decimal => constant is decimal,
            _ => false
        };
    }

    /// <summary>The equality that the key comparer applies to constants, or null when the comparer is not known.</summary>
    private static Func<object, object, bool>? Equality(bool sorted, IOperation? comparer, ITypeSymbol keyType)
    {
        var text = keyType.SpecialType == SpecialType.System_String;
        var stripped = comparer is null ? null : MemberFacts.Strip(comparer);
        if (stripped is null || stripped.ConstantValue is { HasValue: true, Value: null } || IsDefaultComparer(stripped))
            return sorted && text ? null : Equals;

        if (stripped is IPropertyReferenceOperation { Instance: null, Property: { Name: var name } property }
            && SystemTypes.IsNamed(property.ContainingType, "System", "StringComparer") && text)
            return name switch
            {
                "Ordinal" => Equals,
                "OrdinalIgnoreCase" => static (left, right) => StringComparer.OrdinalIgnoreCase.Equals(left, right),
                _ => null
            };

        return null;

        static bool IsDefaultComparer(IOperation operation)
        {
            return operation is IPropertyReferenceOperation { Instance: null, Property: { Name: "Default" } property }
                   && (SystemTypes.IsNamed(property.ContainingType, "System.Collections.Generic", "EqualityComparer", 1)
                       || SystemTypes.IsNamed(property.ContainingType, "System.Collections.Generic", "Comparer", 1));
        }
    }

    private static bool Contains(List<object> keys, object key, Func<object, object, bool> equal)
    {
        foreach (var other in keys)
            if (equal(other, key))
                return true;

        return false;
    }

    private static bool SameType(ITypeSymbol? left, ITypeSymbol? right)
    {
        return left is not null && right is not null && SymbolEqualityComparer.Default.Equals(left.OriginalDefinition, right.OriginalDefinition);
    }

    private static IParameterSymbol? Parameter(IMethodSymbol method, string name)
    {
        foreach (var parameter in method.Parameters)
            if (parameter.Name == name)
                return parameter;

        return null;
    }

    private static bool IsSorted(INamedTypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
            if (current.Name.StartsWith("Sorted", StringComparison.Ordinal) || current.Name.StartsWith("ImmutableSorted", StringComparison.Ordinal))
                return true;

        return false;
    }

    private static bool IsComparerType(ITypeSymbol type)
    {
        return SystemTypes.IsNamed(type, "System.Collections.Generic", "IEqualityComparer", 1) || IsComparerOfOrder(type);
    }

    private static bool IsComparerOfOrder(ITypeSymbol type)
    {
        return SystemTypes.IsNamed(type, "System.Collections.Generic", "IComparer", 1);
    }
}
