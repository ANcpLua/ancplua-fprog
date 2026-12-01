using System.Collections;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;

namespace EvalTool;

/// <summary>Gate 3, executed: calls every public member of the reference (the HappyPath twin) and its namesake in the
/// candidate (the trial's result) with the same inputs and compares what they return.</summary>
/// <remarks>
/// Each assembly loads into a context of its own together with the Domain assembly next to it; framework types are
/// shared. An input is described once from the reference's types and built on each side from that side's types, so
/// a record of the case file is created twice, by the same constructor with the same arguments. A result is compared
/// by its rendering: values, sequences (sets and dictionaries sorted), union values by their case, other objects by
/// their public properties. A member whose parameters the generator cannot fill (a delegate, a span, a generic method)
/// or whose namesake in the candidate has another signature leaves the comparison incomplete, and the harness asks
/// the judge instead.
/// </remarks>
internal static class Comparison
{
    private const int MaximumCalls = 32;
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(3);

    private static readonly HashSet<string> SkippedNames =
        ["Equals", "GetHashCode", "ToString", "Deconstruct", "<Clone>$", "PrintMembers", "GetType", "Finalize", "EqualityContract"];

    public static ComparisonReport Run(string referencePath, string candidatePath)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        var reference = new Side(referencePath, "reference");
        var candidate = new Side(candidatePath, "candidate");
        var generator = new Inputs(reference);
        var members = new List<MemberReport>();
        foreach (var type in reference.Core.GetTypes().Where(IsSourceType).OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            if (type.ContainsGenericParameters)
            {
                members.Add(new MemberReport(TypeKey(type), "not callable", "generic type", 0, 0, []));
                continue;
            }

            var candidateType = candidate.Map(type, reference);
            foreach (var member in Members(type))
                members.Add(Compare(member, type, candidateType, reference, candidate, generator));
        }

        var compared = members.Count(member => member.Status is "agree" or "disagree");
        var agree = members.Count > 0 && members.All(member => member.Status == "agree");
        return new ComparisonReport(members.Count, compared, members.Count(member => member.Status == "disagree"),
            agree, members.Count > 0 && compared == members.Count, members);
    }

    // Public types only, as rubric point 1 reads the surface: a member of an internal type is no caller's to use, and an
    // internal shell type can write files when called.
    private static bool IsSourceType(Type type) =>
        type.IsVisible &&
        !type.Name.Contains('<') &&
        !typeof(Delegate).IsAssignableFrom(type) &&
        !typeof(Attribute).IsAssignableFrom(type) &&
        type.GetCustomAttribute<CompilerGeneratedAttribute>() is null &&
        type.FullName != "Fprog.FunctionalCoreAttribute" &&
        !type.FullName!.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal) &&
        !type.FullName.StartsWith("System.", StringComparison.Ordinal);

    private static IEnumerable<MemberInfo> Members(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        if (!type.IsAbstract)
            foreach (var constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
                yield return constructor;
        foreach (var method in type.GetMethods(flags).OrderBy(Signature, StringComparer.Ordinal))
            if (!method.IsSpecialName && !SkippedNames.Contains(method.Name) && method.GetCustomAttribute<CompilerGeneratedAttribute>() is null)
                yield return method;
        foreach (var property in type.GetProperties(flags).OrderBy(property => property.Name, StringComparer.Ordinal))
            if (property.CanRead && property.GetMethod!.IsPublic && property.GetIndexParameters().Length == 0 &&
                !SkippedNames.Contains(property.Name))
                yield return property;
        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).OrderBy(field => field.Name, StringComparer.Ordinal))
            if (!field.IsSpecialName)
                yield return field;
    }

    private static MemberReport Compare(MemberInfo member, Type type, Type? candidateType, Side reference, Side candidate, Inputs generator)
    {
        var name = $"{TypeKey(type)}::{Signature(member)}";
        if (candidateType is null)
            return new MemberReport(name, "missing", "the candidate has no type " + type.FullName, 0, 0, []);
        var isStatic = member switch
        {
            MethodInfo method => method.IsStatic,
            PropertyInfo property => property.GetMethod!.IsStatic,
            FieldInfo => true,
            _ => true,
        };
        var parameters = member switch
        {
            MethodBase method => method.GetParameters().Select(parameter => parameter.ParameterType).ToArray(),
            _ => [],
        };
        if (member is MethodInfo { ContainsGenericParameters: true })
            return new MemberReport(name, "not callable", "generic method", 0, 0, []);
        if (parameters.Any(parameter => parameter.IsByRef || parameter.IsPointer || parameter.IsByRefLike))
            return new MemberReport(name, "not callable", "by-reference or span parameter", 0, 0, []);

        var counterpart = Counterpart(member, candidateType, reference, candidate);
        if (counterpart is null)
            return new MemberReport(name, "missing", "no member with this signature in the candidate", 0, 0, []);

        var lists = new List<IReadOnlyList<Spec>>();
        if (!isStatic)
        {
            var instances = generator.For(type, 0);
            if (instances is null || instances.Count == 0)
                return new MemberReport(name, "not callable", "no way to create an instance of " + type.Name, 0, 0, []);
            lists.Add(instances);
        }

        foreach (var parameter in parameters)
        {
            var values = generator.For(parameter, 0);
            if (values is null || values.Count == 0)
                return new MemberReport(name, "not callable", "no inputs for " + TypeKey(parameter), 0, 0, []);
            lists.Add(values);
        }

        var calls = 0;
        var differences = new List<Difference>();
        var disagreeing = 0;
        foreach (var combination in Combinations(lists))
        {
            calls++;
            var expected = Call(member, combination, isStatic, reference, reference);
            if (expected.StartsWith("cannot build input", StringComparison.Ordinal) || expected == "timeout")
                return new MemberReport(name, "not callable", "reference: " + expected, calls, 0, []);
            var actual = Call(counterpart, combination, isStatic, candidate, reference);
            if (actual.StartsWith("cannot build input", StringComparison.Ordinal))
                return new MemberReport(name, "missing", "the candidate takes other inputs: " + actual, calls, 0, []);
            if (expected == actual)
                continue;
            disagreeing++;
            if (differences.Count < 8)
                differences.Add(new Difference(string.Join(", ", combination.Select(spec => spec.Describe())), expected, actual));
        }

        return new MemberReport(name, disagreeing == 0 ? "agree" : "disagree", null, calls, disagreeing, differences);
    }

    private static MemberInfo? Counterpart(MemberInfo member, Type candidateType, Side reference, Side candidate)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        switch (member)
        {
            case ConstructorInfo constructor:
            {
                var types = MapAll(constructor.GetParameters().Select(parameter => parameter.ParameterType), candidate, reference);
                return types is null ? null : candidateType.GetConstructor(BindingFlags.Public | BindingFlags.Instance, types);
            }
            case MethodInfo method:
            {
                var types = MapAll(method.GetParameters().Select(parameter => parameter.ParameterType), candidate, reference);
                if (types is null)
                    return null;
                var found = candidateType.GetMethod(method.Name, flags, null, types, null);
                return found is not null && found.IsStatic == method.IsStatic &&
                       found.ReturnType == candidate.Map(method.ReturnType, reference) ? found : null;
            }
            case PropertyInfo property:
            {
                var found = candidateType.GetProperty(property.Name, flags);
                return found is { CanRead: true } && found.PropertyType == candidate.Map(property.PropertyType, reference) &&
                       found.GetMethod!.IsStatic == property.GetMethod!.IsStatic ? found : null;
            }
            case FieldInfo field:
            {
                var found = candidateType.GetField(field.Name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
                return found is not null && found.FieldType == candidate.Map(field.FieldType, reference) ? found : null;
            }
            default:
                return null;
        }
    }

    private static Type[]? MapAll(IEnumerable<Type> types, Side side, Side reference)
    {
        var mapped = types.Select(type => side.Map(type, reference)).ToArray();
        return mapped.Any(type => type is null) ? null : mapped.Select(type => type!).ToArray();
    }

    /// <summary>Every combination when there are few, otherwise a fixed sample that starts with the first values.</summary>
    private static IEnumerable<Spec[]> Combinations(List<IReadOnlyList<Spec>> lists)
    {
        if (lists.Count == 0)
        {
            yield return [];
            yield break;
        }

        var total = lists.Aggregate(1L, (product, list) => product * list.Count);
        if (total <= MaximumCalls)
        {
            for (long index = 0; index < total; index++)
            {
                var rest = index;
                var combination = new Spec[lists.Count];
                for (var position = lists.Count - 1; position >= 0; position--)
                {
                    combination[position] = lists[position][(int)(rest % lists[position].Count)];
                    rest /= lists[position].Count;
                }

                yield return combination;
            }

            yield break;
        }

        var random = new Random(20261201);
        yield return lists.Select(list => list[0]).ToArray();
        for (var call = 1; call < MaximumCalls; call++)
            yield return lists.Select(list => list[random.Next(list.Count)]).ToArray();
    }

    /// <summary>Calls the member on one side and renders the result, or the type of the exception it throws.</summary>
    private static string Call(MemberInfo member, Spec[] combination, bool isStatic, Side side, Side reference)
    {
        string? rendered = null;
        var thread = new Thread(() =>
        {
            try
            {
                var values = combination.Select(spec => spec.Build(side, reference)).ToArray();
                var target = isStatic ? null : values[0];
                var arguments = isStatic ? values : values[1..];
                var result = member switch
                {
                    ConstructorInfo constructor => constructor.Invoke(arguments),
                    MethodInfo method => method.Invoke(target, arguments),
                    PropertyInfo property => property.GetValue(target),
                    FieldInfo field => field.GetValue(null),
                    _ => null,
                };
                if (member is MethodInfo { ReturnType: var returnType } && returnType == typeof(void))
                    result = "void";
                rendered = Render.Value(result, 0);
            }
            catch (BuildException exception)
            {
                rendered = "cannot build input: " + exception.Message;
            }
            catch (Exception exception)
            {
                var inner = exception is TargetInvocationException { InnerException: { } cause } ? cause : exception;
                rendered = "throws " + inner.GetType().FullName;
            }
        }, 64 * 1024 * 1024) { IsBackground = true };
        thread.Start();
        return thread.Join(CallTimeout) ? rendered ?? "null" : "timeout";
    }

    internal static string TypeKey(Type type) => type switch
    {
        { IsArray: true } => TypeKey(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]",
        { IsByRef: true } => TypeKey(type.GetElementType()!) + "&",
        { IsGenericParameter: true } => type.Name,
        { IsGenericType: true } => (type.Namespace is { } ns ? ns + "." : "") + NestedName(type) + "<" +
                                   string.Join(",", type.GetGenericArguments().Select(TypeKey)) + ">",
        _ => (type.Namespace is { } ns ? ns + "." : "") + NestedName(type),
    };

    private static string NestedName(Type type)
    {
        var name = type.Name.Split('`')[0];
        return type.DeclaringType is { } outer && !type.IsGenericParameter ? NestedName(outer) + "." + name : name;
    }

    private static string Signature(MemberInfo member) => member switch
    {
        ConstructorInfo constructor => ".ctor(" + string.Join(", ", constructor.GetParameters().Select(p => TypeKey(p.ParameterType))) + ")",
        MethodInfo method => (method.IsStatic ? "static " : "") + method.Name + "(" +
                             string.Join(", ", method.GetParameters().Select(p => TypeKey(p.ParameterType))) + "): " + TypeKey(method.ReturnType),
        PropertyInfo property => (property.GetMethod!.IsStatic ? "static " : "") + property.Name + ": " + TypeKey(property.PropertyType),
        FieldInfo field => "static " + field.Name + ": " + TypeKey(field.FieldType),
        _ => member.Name,
    };
}

/// <summary>A case assembly and the Domain assembly next to it, loaded into a context of their own.</summary>
internal sealed class Side
{
    public Side(string corePath, string name)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(corePath))!;
        var context = new CaseContext(directory, name);
        Core = context.LoadFromAssemblyPath(Path.GetFullPath(corePath));
        var domain = Path.Combine(directory, "Domain.dll");
        Domain = File.Exists(domain) ? context.LoadFromAssemblyName(new AssemblyName("Domain")) : null;
    }

    public Assembly Core { get; }
    public Assembly? Domain { get; }

    /// <summary>The type on this side that stands for a type of the reference side; framework types are shared.</summary>
    public Type? Map(Type type, Side reference)
    {
        if (type.IsArray)
        {
            var element = Map(type.GetElementType()!, reference);
            return element is null ? null : type.GetArrayRank() == 1 ? element.MakeArrayType() : element.MakeArrayType(type.GetArrayRank());
        }

        if (type.IsByRef || type.IsPointer || type.IsGenericParameter)
            return null;
        if (type.IsGenericType && !type.IsGenericTypeDefinition)
        {
            var definition = Map(type.GetGenericTypeDefinition(), reference);
            var arguments = type.GetGenericArguments().Select(argument => Map(argument, reference)).ToArray();
            return definition is null || arguments.Any(argument => argument is null) ? null : definition.MakeGenericType(arguments!);
        }

        if (type.Assembly == reference.Core)
            return Core.GetType(type.FullName!);
        if (reference.Domain is not null && type.Assembly == reference.Domain)
            return Domain?.GetType(type.FullName!);
        return type;
    }

    private sealed class CaseContext(string directory, string name) : AssemblyLoadContext(name)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var loaded = Assemblies.FirstOrDefault(assembly => assembly.GetName().Name == assemblyName.Name);
            if (loaded is not null)
                return loaded;
            var path = Path.Combine(directory, assemblyName.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}

internal sealed class BuildException(string message) : Exception(message);

/// <summary>An input, described with the reference's types and built on either side.</summary>
internal abstract record Spec
{
    public abstract object? Build(Side side, Side reference);
    public abstract string Describe();

    protected static Type Require(Side side, Type type, Side reference) =>
        side.Map(type, reference) ?? throw new BuildException("no type " + Comparison.TypeKey(type));
}

internal sealed record ValueSpec(object? Value) : Spec
{
    public override object? Build(Side side, Side reference) => Value;
    public override string Describe() => Render.Value(Value, 0);
}

internal sealed record NewSpec(Type Type, Type[] Parameters, Spec[] Arguments) : Spec
{
    public override object? Build(Side side, Side reference)
    {
        var type = Require(side, Type, reference);
        var parameters = Parameters.Select(parameter => Require(side, parameter, reference)).ToArray();
        var constructor = type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, parameters)
                          ?? throw new BuildException("no constructor " + Describe());
        return constructor.Invoke(Arguments.Select(argument => argument.Build(side, reference)).ToArray());
    }

    public override string Describe() => "new " + Comparison.TypeKey(Type).Split('.')[^1] + "(" +
                                         string.Join(", ", Arguments.Select(argument => argument.Describe())) + ")";
}

internal sealed record DefaultSpec(Type Type) : Spec
{
    public override object? Build(Side side, Side reference) => Activator.CreateInstance(Require(side, Type, reference));
    public override string Describe() => "default(" + Comparison.TypeKey(Type).Split('.')[^1] + ")";
}

internal sealed record TupleSpec(Type Type, Spec[] Items) : Spec
{
    public override object? Build(Side side, Side reference) =>
        Activator.CreateInstance(Require(side, Type, reference), Items.Select(item => item.Build(side, reference)).ToArray());

    public override string Describe() => "(" + string.Join(", ", Items.Select(item => item.Describe())) + ")";
}

/// <summary>A collection of the parameter's type filled with the given items, or with the given entries for a dictionary.</summary>
internal sealed record CollectionSpec(Type Type, Spec[] Items, Spec[] Values) : Spec
{
    public override object? Build(Side side, Side reference)
    {
        var type = Require(side, Type, reference);
        if (type.IsArray)
        {
            var array = Array.CreateInstance(type.GetElementType()!, Items.Length);
            for (var index = 0; index < Items.Length; index++)
                array.SetValue(Items[index].Build(side, reference), index);
            return array;
        }

        var arguments = type.GetGenericArguments();
        var definition = type.GetGenericTypeDefinition();
        if (arguments.Length == 2)
        {
            var pairType = typeof(KeyValuePair<,>).MakeGenericType(arguments);
            var pairs = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(pairType))!;
            for (var index = 0; index < Items.Length; index++)
                pairs.Add(Activator.CreateInstance(pairType, Items[index].Build(side, reference), Values[index].Build(side, reference)));
            var dictionary = Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(arguments), pairs)!;
            return definition.Name switch
            {
                "Dictionary`2" or "IDictionary`2" or "IReadOnlyDictionary`2" => dictionary,
                "ImmutableDictionary`2" or "IImmutableDictionary`2" => Factory(typeof(ImmutableDictionary), "CreateRange", arguments, pairs, 1),
                "ImmutableSortedDictionary`2" => Factory(typeof(ImmutableSortedDictionary), "CreateRange", arguments, pairs, 1),
                "FrozenDictionary`2" => Factory(typeof(FrozenDictionary), "ToFrozenDictionary", arguments, pairs, 2),
                "SortedDictionary`2" or "SortedList`2" => Activator.CreateInstance(type, dictionary),
                _ => throw new BuildException("no dictionary " + Comparison.TypeKey(type)),
            };
        }

        var element = arguments[0];
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
        foreach (var item in Items)
            list.Add(item.Build(side, reference));
        return definition.Name switch
        {
            "List`1" or "IEnumerable`1" or "IList`1" or "ICollection`1" or "IReadOnlyList`1" or "IReadOnlyCollection`1" => list,
            "ImmutableArray`1" => Factory(typeof(ImmutableArray), "CreateRange", arguments, list, 1),
            "ImmutableList`1" or "IImmutableList`1" => Factory(typeof(ImmutableList), "CreateRange", arguments, list, 1),
            "ImmutableHashSet`1" or "IImmutableSet`1" => Factory(typeof(ImmutableHashSet), "CreateRange", arguments, list, 1),
            "ImmutableSortedSet`1" => Factory(typeof(ImmutableSortedSet), "CreateRange", arguments, list, 1),
            "FrozenSet`1" => Factory(typeof(FrozenSet), "ToFrozenSet", arguments, list, 2),
            "ISet`1" or "IReadOnlySet`1" => Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(element), list),
            "HashSet`1" or "SortedSet`1" or "Queue`1" or "Stack`1" or "LinkedList`1" or "ReadOnlyCollection`1" or "Collection`1" =>
                Activator.CreateInstance(type, list),
            _ => throw new BuildException("no collection " + Comparison.TypeKey(type)),
        };
    }

    private static object? Factory(Type owner, string name, Type[] arguments, object source, int parameterCount)
    {
        var method = owner.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(candidate => candidate.Name == name && candidate.IsGenericMethodDefinition &&
                                candidate.GetGenericArguments().Length == arguments.Length &&
                                candidate.GetParameters().Length == parameterCount &&
                                candidate.GetParameters()[0].ParameterType.IsGenericType &&
                                candidate.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .First()
            .MakeGenericMethod(arguments);
        var extra = Enumerable.Repeat<object?>(null, parameterCount - 1);
        return method.Invoke(null, [source, .. extra]);
    }

    public override string Describe() => Values.Length == 0
        ? "[" + string.Join(", ", Items.Select(item => item.Describe())) + "]"
        : "{" + string.Join(", ", Items.Zip(Values, (key, value) => key.Describe() + ": " + value.Describe())) + "}";
}

/// <summary>Inputs per parameter type: a few ordinary values and the edges (zero, negative, empty).</summary>
internal sealed class Inputs(Side reference)
{
    private const int MaximumDepth = 3;

    // The generic collections that CollectionSpec builds.
    private static readonly HashSet<string> KnownCollections =
    [
        "List`1", "IEnumerable`1", "IList`1", "ICollection`1", "IReadOnlyList`1", "IReadOnlyCollection`1", "ImmutableArray`1",
        "ImmutableList`1", "IImmutableList`1", "ImmutableHashSet`1", "IImmutableSet`1", "ImmutableSortedSet`1", "FrozenSet`1",
        "ISet`1", "IReadOnlySet`1", "HashSet`1", "SortedSet`1", "Queue`1", "Stack`1", "LinkedList`1", "ReadOnlyCollection`1",
        "Collection`1", "Dictionary`2", "IDictionary`2", "IReadOnlyDictionary`2", "ImmutableDictionary`2",
        "IImmutableDictionary`2", "ImmutableSortedDictionary`2", "FrozenDictionary`2", "SortedDictionary`2", "SortedList`2",
    ];

    private readonly Dictionary<(Type, int), IReadOnlyList<Spec>?> _cache = [];

    public IReadOnlyList<Spec>? For(Type type, int depth)
    {
        if (_cache.TryGetValue((type, depth), out var known))
            return known;
        _cache[(type, depth)] = null;
        var found = depth > MaximumDepth ? null : Create(type, depth);
        _cache[(type, depth)] = found;
        return found;
    }

    private IReadOnlyList<Spec>? Create(Type type, int depth)
    {
        if (Values(type) is { } values)
            return values.Select(value => (Spec)new ValueSpec(value)).ToList();
        if (type.IsEnum)
            return Enum.GetValues(type).Cast<object>().Take(4).Select(value => (Spec)new ValueSpec(value)).ToList();
        if (Nullable.GetUnderlyingType(type) is { } underlying)
            return For(underlying, depth) is { } inner ? [new ValueSpec(null), .. inner.Take(3)] : null;
        if (type.IsByRefLike || type.IsPointer || type.IsByRef || typeof(Delegate).IsAssignableFrom(type) || type.ContainsGenericParameters)
            return null;
        if (type.IsArray)
            return type.GetArrayRank() == 1 ? Sequence(type, type.GetElementType()!, depth) : null;
        if (type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple`", StringComparison.Ordinal))
        {
            var elements = type.GetGenericArguments().Select(argument => For(argument, depth + 1)).ToList();
            if (elements.Any(element => element is null || element.Count == 0))
                return null;
            return Enumerable.Range(0, 3)
                .Select(index => (Spec)new TupleSpec(type, elements.Select(element => element![index % element.Count]).ToArray()))
                .ToList();
        }

        if (type.IsGenericType && type.Namespace is { } ns && ns.StartsWith("System.Collections", StringComparison.Ordinal))
        {
            if (!KnownCollections.Contains(type.GetGenericTypeDefinition().Name))
                return null;
            var arguments = type.GetGenericArguments();
            return arguments.Length switch
            {
                1 => Sequence(type, arguments[0], depth),
                2 => Dictionary(type, arguments[0], arguments[1], depth),
                _ => null,
            };
        }

        if (type == typeof(object))
            return [new ValueSpec(null), new ValueSpec(1), new ValueSpec("a")];
        if (type.Assembly != reference.Core && (reference.Domain is null || type.Assembly != reference.Domain))
            return null;
        return SourceType(type, depth);
    }

    private IReadOnlyList<Spec>? Sequence(Type type, Type element, int depth)
    {
        var items = For(element, depth + 1)?.Where(spec => spec is not ValueSpec { Value: null }).ToList();
        if (items is null || items.Count == 0)
            return null;
        return
        [
            new CollectionSpec(type, [], []),
            new CollectionSpec(type, [items[0]], []),
            new CollectionSpec(type, items.Take(3).ToArray(), []),
        ];
    }

    private IReadOnlyList<Spec>? Dictionary(Type type, Type key, Type value, int depth)
    {
        var keys = For(key, depth + 1)?.Where(spec => spec is not ValueSpec { Value: null }).ToList();
        var values = For(value, depth + 1);
        if (keys is null || keys.Count == 0 || values is null || values.Count == 0)
            return null;
        Spec[] Values(int count) => Enumerable.Range(0, count).Select(index => values[(index + 1) % values.Count]).ToArray();
        return
        [
            new CollectionSpec(type, [], []),
            new CollectionSpec(type, [keys[0]], Values(1)),
            new CollectionSpec(type, keys.Take(3).ToArray(), Values(Math.Min(3, keys.Count))),
        ];
    }

    /// <summary>A type of the case or the Domain assembly: a union from its cases, a closed or abstract type from its
    /// concrete subtypes, a record or class from its widest public constructor.</summary>
    private IReadOnlyList<Spec>? SourceType(Type type, int depth)
    {
        if (type.GetInterfaces().Any(contract => contract.FullName == "System.Runtime.CompilerServices.IUnion") && type.IsValueType)
        {
            var cases = type.GetConstructors()
                .Where(constructor => constructor.GetParameters().Length == 1)
                .SelectMany(constructor =>
                {
                    var parameter = constructor.GetParameters()[0].ParameterType;
                    return (For(parameter, depth + 1) ?? []).Take(2)
                        .Select(spec => (Spec)new NewSpec(type, [parameter], [spec]));
                })
                .Take(6)
                .ToList();
            return cases.Count > 0 ? cases : null;
        }

        if (type.IsAbstract || type.IsInterface)
        {
            var subtypes = type.Assembly.GetTypes()
                .Where(subtype => !subtype.IsAbstract && !subtype.IsInterface && !subtype.ContainsGenericParameters && type.IsAssignableFrom(subtype))
                .OrderBy(subtype => subtype.FullName, StringComparer.Ordinal)
                .SelectMany(subtype => (For(subtype, depth + 1) ?? []).Take(2))
                .Take(6)
                .ToList();
            return subtypes.Count > 0 ? subtypes : null;
        }

        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .Where(constructor => !constructor.GetParameters().Any(parameter => parameter.ParameterType == type))
            .Select(constructor => (Constructor: constructor,
                Lists: constructor.GetParameters().Select(parameter => For(parameter.ParameterType, depth + 1)).ToList()))
            .Where(candidate => candidate.Lists.All(list => list is { Count: > 0 }))
            .OrderByDescending(candidate => candidate.Lists.Count)
            .ToList();
        if (constructors.Count == 0)
            return type.IsValueType ? [new DefaultSpec(type)] : null;
        var (chosen, lists) = constructors[0];
        var parameters = chosen.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
        if (parameters.Length == 0)
            return [new NewSpec(type, [], [])];
        return Enumerable.Range(0, 3)
            .Select(index => (Spec)new NewSpec(type, parameters, lists.Select(list => list![index % list.Count]).ToArray()))
            .DistinctBy(spec => spec.Describe())
            .ToList();
    }

    private static object[]? Values(Type type)
    {
        if (type == typeof(bool)) return [false, true];
        if (type == typeof(int)) return [0, 1, -1, 2, 7, 100];
        if (type == typeof(long)) return [0L, 1L, -1L, 2L, 7L, 100L];
        if (type == typeof(short)) return [(short)0, (short)1, (short)-1, (short)7];
        if (type == typeof(sbyte)) return [(sbyte)0, (sbyte)1, (sbyte)-1, (sbyte)7];
        if (type == typeof(byte)) return [(byte)0, (byte)1, (byte)7, (byte)255];
        if (type == typeof(ushort)) return [(ushort)0, (ushort)1, (ushort)7];
        if (type == typeof(uint)) return [0u, 1u, 7u, 100u];
        if (type == typeof(ulong)) return [0UL, 1UL, 7UL, 100UL];
        if (type == typeof(double)) return [0.0, 1.5, -2.25, 100.0];
        if (type == typeof(float)) return [0f, 1.5f, -2.25f, 100f];
        if (type == typeof(decimal)) return [0m, 1.5m, -2.25m, 100m];
        if (type == typeof(char)) return ['a', 'Z', '0', ' '];
        if (type == typeof(string)) return ["", "a", "Hello", "42", "-7", "2026-01-31", "zebra apple"];
        if (type == typeof(Guid)) return [Guid.Empty, new Guid("0f8fad5b-d9cb-469f-a165-70867728950e")];
        if (type == typeof(DateTime)) return [new DateTime(2026, 1, 31, 10, 30, 0, DateTimeKind.Utc), new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified)];
        if (type == typeof(DateTimeOffset)) return [new DateTimeOffset(2026, 1, 31, 10, 30, 0, TimeSpan.Zero), new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.FromHours(2))];
        if (type == typeof(DateOnly)) return [new DateOnly(2026, 1, 31), new DateOnly(2024, 2, 29)];
        if (type == typeof(TimeOnly)) return [new TimeOnly(0, 0), new TimeOnly(13, 45)];
        if (type == typeof(TimeSpan)) return [TimeSpan.Zero, TimeSpan.FromMinutes(90)];
        if (type == typeof(TimeZoneInfo)) return [TimeZoneInfo.Utc, TimeZoneInfo.CreateCustomTimeZone("Plus2", TimeSpan.FromHours(2), "Plus2", "Plus2")];
        if (type == typeof(CultureInfo)) return [CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("de-DE")];
        if (type == typeof(Uri)) return [new Uri("https://example.com/a/b.txt")];
        return null;
    }
}

/// <summary>Renders a result so that equal results of the two sides give the same text.</summary>
internal static class Render
{
    private const int MaximumDepth = 6;
    private const int MaximumItems = 50;

    public static string Value(object? value, int depth)
    {
        if (value is null)
            return "null";
        if (depth > MaximumDepth)
            return "...";
        var type = value.GetType();
        switch (value)
        {
            case string text:
                return JsonSerializer.Serialize(text);
            case char character:
                return "'" + character + "'";
            case bool flag:
                return flag ? "true" : "false";
            case Enum:
                return type.Name + "." + value;
            case DateTime time:
                return "DateTime " + time.ToString("O", CultureInfo.InvariantCulture);
            case DateTimeOffset time:
                return "DateTimeOffset " + time.ToString("O", CultureInfo.InvariantCulture);
            case IFormattable formattable when type.IsPrimitive || value is decimal or TimeSpan or Guid or DateOnly or TimeOnly or Half or Int128 or UInt128:
                return type.Name + " " + formattable.ToString(null, CultureInfo.InvariantCulture);
            case Type described:
                return "typeof(" + described.Name + ")";
            case Delegate:
                return "delegate " + Name(type);
            case CultureInfo culture:
                return "culture " + culture.Name;
            case TimeZoneInfo zone:
                return "zone " + zone.Id;
            case Uri uri:
                return "uri " + uri.OriginalString;
        }

        if (type.GetInterfaces().Any(contract => contract.FullName == "System.Runtime.CompilerServices.IUnion"))
            return Name(type) + "(" + Value(type.GetProperty("Value")?.GetValue(value), depth + 1) + ")";
        if (value is ITuple tuple && type.FullName!.StartsWith("System.ValueTuple", StringComparison.Ordinal))
            return "(" + string.Join(", ", Enumerable.Range(0, tuple.Length).Select(index => Value(tuple[index], depth + 1))) + ")";
        if (value is IEnumerable sequence)
        {
            var items = new List<string>();
            foreach (var item in sequence)
            {
                if (items.Count == MaximumItems)
                {
                    items.Add("...");
                    break;
                }

                items.Add(Value(item, depth + 1));
            }

            if (IsUnordered(type))
                items.Sort(StringComparer.Ordinal);
            return Name(type) + "[" + string.Join(", ", items) + "]";
        }

        if (type.Assembly == typeof(object).Assembly || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true &&
            !type.IsGenericType)
            return Name(type) + " " + Convert.ToString(value, CultureInfo.InvariantCulture);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0 && property.Name != "EqualityContract")
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => property.Name + "=" + Safe(() => property.GetValue(value), depth));
        var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .Select(field => field.Name + "=" + Safe(() => field.GetValue(value), depth));
        return Name(type) + "{" + string.Join(", ", properties.Concat(fields)) + "}";
    }

    private static string Safe(Func<object?> read, int depth)
    {
        try
        {
            return Value(read(), depth + 1);
        }
        catch (Exception exception)
        {
            var inner = exception is TargetInvocationException { InnerException: { } cause } ? cause : exception;
            return "throws " + inner.GetType().FullName;
        }
    }

    private static bool IsUnordered(Type type)
    {
        if (type.Name.StartsWith("Sorted", StringComparison.Ordinal) || type.Name.StartsWith("ImmutableSorted", StringComparison.Ordinal))
            return false;
        return type.GetInterfaces().Any(contract => contract.IsGenericType &&
                                                    contract.GetGenericTypeDefinition() is var definition &&
                                                    (definition == typeof(ISet<>) || definition == typeof(IReadOnlySet<>) ||
                                                     definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>)));
    }

    private static string Name(Type type)
    {
        var name = type.Name.Split('`')[0];
        // A generic parameter's DeclaringType is the type that declares it, whose name lists the parameter again.
        if (type.DeclaringType is { } outer && !type.IsGenericParameter)
            name = Name(outer) + "." + name;
        return type.IsGenericType ? name + "<" + string.Join(",", type.GetGenericArguments().Select(Name)) + ">" : name;
    }
}

internal sealed record Difference(string Input, string Reference, string Candidate);

internal sealed record MemberReport(string Member, string Status, string? Reason, int Calls, int Disagreeing, List<Difference> Differences);

internal sealed record ComparisonReport(int Members, int Compared, int Disagreeing, bool Agree, bool Complete, List<MemberReport> Details);
