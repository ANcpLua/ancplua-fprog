using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ancplua_fprog.Shared;

// Positions: the result of IndexOf, LastIndexOf and their Any forms on a string, a span or a one-dimensional array is -1
// or a position in the searched collection (CLAUDE.md, "FP0302: partial members", known fact).
internal static partial class PartialUseGuards
{
    private static readonly ImmutableHashSet<string> SearchNames = ImmutableHashSet.Create(StringComparer.Ordinal,
        "IndexOf", "LastIndexOf", "IndexOfAny", "LastIndexOfAny", "IndexOfAnyExcept", "LastIndexOfAnyExcept",
        "IndexOfAnyInRange", "LastIndexOfAnyInRange", "IndexOfAnyExceptInRange", "LastIndexOfAnyExceptInRange");

    /// <summary>
    ///     The collection a search call searches and how far its last found position lies from the end: 1 for a search
    ///     that finds one element, so a found position is at most <c>n - 1</c>; 0 for a search for a sequence or by
    ///     culture, since an empty needle, or one the culture ignores, matches at <c>n</c> (measured 2026-12-01:
    ///     <c>"abc".LastIndexOf("", StringComparison.Ordinal)</c> and <c>"abc".LastIndexOf("­",
    ///     StringComparison.InvariantCulture)</c> are 3, <c>"".IndexOf('­', StringComparison.InvariantCulture)</c>
    ///     is 0). Null for a call that is no such search, and for the non-generic <c>Array</c> search of an array that is
    ///     not one-dimensional with lower bound 0, whose miss is its lower bound minus 1.
    /// </summary>
    private static (IOperation Searched, int Tail)? SearchOf(IInvocationOperation call)
    {
        var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
        if (method.ReturnType.SpecialType != SpecialType.System_Int32 || !SearchNames.Contains(method.Name))
            return null;

        var definition = method.OriginalDefinition;
        var owner = definition.ContainingType;
        if (owner.SpecialType == SpecialType.System_String)
            return !definition.IsStatic && call.Instance is { } text ? (text, ElementSearchOfText(definition, call) ? 1 : 0) : null;

        var array = owner.SpecialType == SpecialType.System_Array;
        if (!definition.IsStatic || !array && !Mutators.IsSystemType(owner, "MemoryExtensions"))
            return null;

        // A reduced extension call has its receiver as the instance; the static form has it as the first argument.
        var searched = call.TargetMethod.ReducedFrom is not null
            ? call.Instance
            : call.Arguments.FirstOrDefault(static argument => argument.Parameter?.Ordinal == 0)?.Value;
        if (searched is null)
            return null;

        if (array)
            return Unwrap(searched)?.Type is IArrayTypeSymbol { IsSZArray: true } ? (searched, 1) : null;

        return (searched, ElementSearchOfSpan(definition) ? 1 : 0);
    }

    // string.IndexOf and LastIndexOf for a char or a Rune, ordinal by default or by a constant Ordinal or
    // OrdinalIgnoreCase; IndexOfAny and LastIndexOfAny for a set of chars.
    private static bool ElementSearchOfText(IMethodSymbol definition, IInvocationOperation call)
    {
        if (definition.Parameters.IsEmpty)
            return false;

        var needle = definition.Parameters[0].Type;
        if (!(needle.SpecialType == SpecialType.System_Char
              || needle is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Char }
              || SystemTypes.IsNamed(needle, "System.Text", "Rune")))
            return false;

        foreach (var argument in call.Arguments)
            if (Mutators.IsSystemType(argument.Parameter?.Type, "StringComparison")
                && argument.Value.ConstantValue is not { HasValue: true, Value: (int)StringComparison.Ordinal or (int)StringComparison.OrdinalIgnoreCase })
                return false;

        return true;
    }

    // MemoryExtensions: IndexOf and LastIndexOf for one value of the element type, and the Any forms, which find one
    // element of a set or a range, except for a SearchValues<string>, which finds a sequence.
    private static bool ElementSearchOfSpan(IMethodSymbol definition)
    {
        if (definition.Parameters.Length < 2)
            return false;

        if (definition.Name.Contains("Any"))
            return !definition.Parameters.Any(static parameter => parameter.Type is INamedTypeSymbol { Name: "SearchValues", Arity: 1 } values
                                                                  && values.TypeArguments[0].SpecialType == SpecialType.System_String);

        return definition.Parameters[1].Type is ITypeParameterSymbol;
    }

    private sealed partial class Guard
    {
        // The variable that stands for the result of each search call the guard reads, and the known facts about them.
        private readonly Dictionary<IOperation, Linear> _positions = new();
        private readonly HashSet<int> _positionVariables = [];
        private readonly List<Formula> _positionFacts = [];

        /// <summary>
        ///     The result <c>r</c> of a search call, a variable with the known facts <c>r &gt;= -1</c> and, when the call
        ///     searches the collection of the use and its size is the same from the call to the use, <c>r &lt;= n - 1</c>
        ///     for a search that finds one element and <c>r &lt;= n</c> for any other. Null for any other call.
        /// </summary>
        private Linear? Position(IInvocationOperation call)
        {
            if (_positions.TryGetValue(call, out var known))
                return known;

            if (SearchOf(call) is not { } search)
                return null;

            _variables.Add(new Variable(call, null));
            var index = _variables.Count - 1;
            var result = Linear.Of(index);
            _positions[call] = result;
            _positionVariables.Add(index);
            _positionFacts.Add(Compare(result, BinaryOperatorKind.GreaterThanOrEqual, Linear.Constant(-1)));
            if (SearchesTheCollection(search.Searched) && Linear.Of(SizeVariable).Minus(Linear.Constant(search.Tail)) is { } last)
                _positionFacts.Add(Compare(result, BinaryOperatorKind.LessThanOrEqual, last));

            return result;
        }

        /// <summary>
        ///     True when the search reads the collection of the use and nothing writes it from that read to the use. The
        ///     search reads its receiver or first argument before its other arguments run, and a span receiver is passed
        ///     by reference, so a write inside the arguments of the search or of the use counts as well, unlike a read of
        ///     a subject there.
        /// </summary>
        private bool SearchesTheCollection(IOperation searched)
        {
            if (!IsCollection(searched) || _collectionPath is not { } path)
                return false;

            var registering = _registering;
            _registering = false;
            try
            {
                if (!SizeStable(searched))
                    return false;
            }
            finally
            {
                _registering = registering;
            }

            var tree = _use.Syntax.SyntaxTree;
            var start = searched.Syntax.Span.End;
            var end = _use.Syntax.Span.End;
            return !WrittenAs(path).Any(symbol => _body.Of(symbol).EndingWithin(start, end)
                .Any(write => write.Operation.Syntax.SyntaxTree == tree));
        }

        // A search result plus or minus a constant, which a local can hold for the guard.
        private bool IsPositionPlusConstant(Linear value)
        {
            return value.VariableCount == 1 && value.Variables.First() is var variable
                                            && _positionVariables.Contains(variable) && value.IsVariablePlusConstant(variable);
        }
    }
}
