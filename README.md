# ANcpLua.Fprog.Analyzers

Roslyn analyzers check C# 15 code against functional-programming rules. Mark the domain types that should be pure,
immutable and total. Each diagnostic identifies a rule violation and suggests a change. Union checks also run
outside the marked core, where FP0803 checks inheritance from core types.

For code that coding agents write and people review, one setting turns findings into build errors. A green build
then means the enabled checks passed. The analyzers trust delegate targets and interface implementations at the
call site. For example, an injected `Func<int>` can read the clock when the core invokes it.

## Install

```xml
<PackageReference Include="ANcpLua.Fprog.Analyzers" Version="0.8.0" PrivateAssets="all" />
```

The package needs the .NET 11 SDK (11.0.100 or later), whose compiler is Roslyn 5.12. It adds the analyzers and
compiles one marker attribute into your project as an `internal` type: `Fprog.FunctionalCoreAttribute`. The analyzers
find the attribute by its full name, so a copy in any assembly works. To declare your own copy, add
`FPROG_NO_ATTRIBUTES` to `DefineConstants`. With `FPROG_TYPES` in `DefineConstants`, the package also compiles the
`public` types `Fprog.Option<T>` and `Fprog.Result<T, TError>` into the project ("No value").

## Mark the functional core

Mark the project that owns the domain with `[assembly: Fprog.FunctionalCore]`: every type of the assembly is then
core, and no per-type attribute exists whose removal would take a type out of the checks. In a project that mixes
core and shell types, mark each core type with `[Fprog.FunctionalCore]`; the types nested in it are core as well.

```csharp
using System.Collections.Immutable;

[assembly: Fprog.FunctionalCore]

public sealed record Order(string Id, ImmutableArray<decimal> Lines);

public static class Orders
{
    public static void AddLine(List<decimal> lines, decimal line) => lines.Add(line);

    public static decimal First(Order order) => order.Lines.First();
}
```

The build reports:

```text
Orders.cs(9,24): warning FP0101: 'AddLine' has a void result; return what it computes instead: the new state as a 'with' copy or a new record, a result value for an outcome that can fail, or a Func delegate in place of an Action delegate
Orders.cs(9,76): warning FP0104: Leave the data reached from parameter 'lines' unchanged and return a changed copy instead: a 'with' expression for a record, a new immutable collection for elements
Orders.cs(11,61): warning FP0302: 'First' fails for some inputs; return the failure as Fprog.Option<T> or Fprog.Result<T, TError>, which the package compiles into the project that defines FPROG_TYPES; instead of 'First': a list pattern [var first, ..], or FirstOrDefault() over a nullable element type
```

Written as the messages say, the same class is silent. Its project defines `FPROG_TYPES` ("No value" below):

```csharp
using Fprog;

public static class Orders
{
    public static ImmutableArray<decimal> AddLine(ImmutableArray<decimal> lines, decimal line) => lines.Add(line);

    public static Option<decimal> First(Order order)
        => order.Lines is [var first, ..] ? new Some<decimal>(first) : new None();
}
```

`First` returns `None` for an order without lines. A value such as `0m` in its place would look like a real first
line to the caller and to the rules.

I/O, clocks, randomness and `async` work belong to the shell around the core, another project or the unmarked types
of a mixed one: the shell does the work and hands plain values to the core.

## Unions

A union is a C# 15 `union` type or a `closed` class or record. The compiler knows its cases, so a `switch`
expression that names every case needs no catch-all arm.

```csharp
public closed record Shape;
public sealed record Circle(double Radius) : Shape;
public sealed record Square(double Side) : Shape;

public static class Geometry
{
    public static double Area(Shape shape) => shape switch
    {
        Circle c => Math.PI * c.Radius * c.Radius,
        Square s => s.Side * s.Side,
    };
}
```

The union rules keep it that way: every case is named, no arm swallows the cases added later, and no empty union
value is created.

## No value

A result that can be missing or can fail is a union. The package supplies two, `Fprog.Option<T>` with the cases
`Some<T>` and `None`, and `Fprog.Result<T, TError>` with the cases `Ok<T>` and `Error<TError>`. It compiles them
from source into a project that defines `FPROG_TYPES`:

```xml
<PropertyGroup>
  <DefineConstants>$(DefineConstants);FPROG_TYPES</DefineConstants>
</PropertyGroup>
```

```csharp
public static Result<int, string> Share(int total, int parts)
    => parts > 0 ? new Ok<int>(total / parts) : new Error<string>("no parts");

public static string Show(Option<decimal> first) => first switch
{
    Some<decimal> line => line.Value.ToString(CultureInfo.InvariantCulture),
    None => "no lines",
};
```

The types are `public` because they cross project boundaries. Define `FPROG_TYPES` in the project that owns the
domain; the projects that reference it, a shell or a test project, use its types and match on them. A second
project that defines `FPROG_TYPES` compiles a second copy, the compiler warns with CS0436, and the two
`Option<T>` types do not convert into each other. Each case wraps its value in a record struct of its own, so
`Option<object>` and `Result<string, string>` still tell their cases apart. The union rules apply to both types as to
any union, so `default(Option<int>)` gets FP0404. FP0103, FP0301, FP0302, FP0303 and FP0405 name the two types in
their messages.

## Use it with a coding agent

Turn the findings into errors, so that a build with a finding fails. In `.editorconfig`:

```ini
[*.cs]
dotnet_analyzer_diagnostic.category-Functional.severity = error
```

Tell the agent what the core is. A block for the `AGENTS.md` of your repository:

```markdown
## Functional core

- Keep the domain logic pure, immutable and total. The domain project carries `[assembly: Fprog.FunctionalCore]`;
  in a project that mixes core and shell code, each core type carries `[Fprog.FunctionalCore]`. Keep these
  attributes in place: removing one takes its code out of the checks. Run the enabled `FP` rules on every build.
  Review callbacks and interface implementations supplied to the core for hidden effects.
- An `FP####` finding says what to write instead. Change the code that way and keep the rule switched on: leave
  `#pragma warning disable`, `[SuppressMessage]` and `<NoWarn>` for `FP` rules out of the source and the project
  files. FP0901 reports the first two in the core and fails the build. Switching a rule off is the owner's
  decision, in `.editorconfig`.
- I/O, clocks, randomness, tasks and third-party calls live in the shell: code outside the core. The shell does the
  work and passes plain values into the core.
- Model alternatives as a `union` type or a `closed` record, and match them with a `switch` that names every case.
- Return a value that can be missing as `Fprog.Option<T>` and a result that can fail as `Fprog.Result<T, TError>`.
  The project that owns the domain defines `FPROG_TYPES`; the other projects reference it. A default such as `0`
  or `""` in place of a missing value looks like a real result to the caller and to the rules.
- When a finding looks wrong, show the owner the code and the message.
```

## Rules

All rules have category `Functional`. FP0901 has severity `Error` and the tag `NotConfigurable`, so
`#pragma warning disable`, `<NoWarn>` and `.editorconfig` leave its findings in place; the other rules have severity
`Warning`.

| ID | Inside the core, the rule reports | Write instead |
| --- | --- | --- |
| FP0101 | a `void` result: method, operator, local function, delegate | return the new value |
| FP0102 | a hidden input: clock, local time zone, platform, new GUID, current culture, hash code, process-wide or mutable static state, including members that read it without naming it, such as `new DateTimeOffset(dateTime)`, and the enumeration order of a hash set or dictionary whose key hashes differently in each process, such as `string.Join(",", names)` over an `ImmutableHashSet<string>` | take the value as a parameter; the message names the input and what to write. For hash order: sort before the order matters, as in `Order(StringComparer.Ordinal)` or a dictionary's `OrderBy(pair => pair.Key, StringComparer.Ordinal)`, or hold a sorted collection with `StringComparer.Ordinal`; membership, size, set algebra, `Count`, `Sum` and conversion to another hash set stay silent |
| FP0103 | a `ref` or `out` parameter | return `Fprog.Option<T>` or `Fprog.Result<T, TError>` for a value that can be missing or fail, a record otherwise; `in` and `ref readonly` are allowed |
| FP0104 | a write into memory the caller owns | return a changed copy: `with`, an immutable collection |
| FP0105 | a change of state after construction | return a new instance |
| FP0106 | formatting, parsing, comparing, sorting or searching by the current culture, including LINQ to Objects `orderby` on a string key, sorting with `Comparer<string>.Default`, searching a string span with a string as the comparable, and creating a sorted collection of strings without a comparer (`names.ToImmutableSortedSet()`, `ImmutableSortedSet<string>.Empty`, `new SortedSet<string>()`) | pass an explicit culture for formatting and parsing, `StringComparison.Ordinal` for comparison, or `StringComparer.Ordinal` for sorting, binary search and sorted collections, as in `names.ToImmutableSortedSet(StringComparer.Ordinal)` |
| FP0107 | a pointer or `unsafe` code | `Span<T>`, `ReadOnlySpan<T>`, `Memory<T>` |
| FP0201 | a field without `readonly` or `const` | `readonly`, and a new instance for a new value |
| FP0202 | a property with a `set` accessor | `init` or get-only, and a `with` copy |
| FP0203 | a mutable collection or writable memory in a field or property of a core type: record, class, struct, interface or static class, instance or static | `ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableDictionary<TKey, TValue>`, a frozen collection; an `ImmutableSortedSet` or `ImmutableSortedDictionary` with `StringComparer.Ordinal` when the order leaves the collection |
| FP0301 | `throw`, a `Throw…` helper, a `[DoesNotReturn]` call | return `Fprog.Result<T, TError>` or `Fprog.Option<T>`, or an error case of a union of your own |
| FP0302 | partial operations: a framework member that fails for ordinary input, such as `Parse`, `Convert.ToInt32(long)`, `First`, `Single`, `new DateTime(y, m, d)`, `new Uri(text)`, `Math.Clamp(v, lo, hi)` with unchecked bounds, `text.Substring(start)` without a length test, `list.Sort()` over a type without `IComparable`, a format from a variable; a dictionary indexer, an unguarded index or integer division, or a downcast | return `Fprog.Option<T>` or `Fprog.Result<T, TError>` for the failing inputs, and reach them with `TryParse`, `TryGetValue`, a list pattern, or a test that rules out the failing arguments, such as `lo <= hi`; the message names the alternative. Constant arguments that work stay silent: `new DateTime(2026, 1, 1)`, `value.ToString("D4", CultureInfo.InvariantCulture)`, distinct constant keys in a dictionary initializer, and so do `Encoding.UTF8.GetString(bytes)` and `path.Substring(path.LastIndexOf('/') + 1)`. For a narrowing integer conversion, check the range before casting |
| FP0303 | `null` or `default` as a result, `T?` in a return type, the `!` operator | `Fprog.Option<T>`, `Fprog.Result<T, TError>`, or a union of your own with an empty case |
| FP0304 | the default `ImmutableArray<T>`, which wraps no array: `default`, `default(ImmutableArray<T>)`, `new ImmutableArray<T>()`, `new()`, also as a parameter's default value | `[]` or `ImmutableArray<T>.Empty`; test a value from outside with `IsDefault` or `IsDefaultOrEmpty` |
| FP0401 | a class or record that is neither `sealed`, `static` nor `closed` | add the modifier |
| FP0405 | a flag tuple in a result type: a tuple with a `bool` and an element of another type, such as `(bool Found, string Name)`, also inside a type argument such as `IEnumerable<(bool, int)>` | `Fprog.Option<T>`, `Fprog.Result<T, TError>` or a union of your own; a record for a `bool` that is data of its own |
| FP0601 | a runtime type test on `object`, `dynamic` or a type parameter; any `dynamic` | a constraint and its member, a function parameter, a union |
| FP0701 | a closure that captures a variable assigned after its declaration or passed by writable reference, including as an extension receiver | capture a local that is assigned once, or pass the value in |
| FP0801 | a shell type: I/O, network, processes, threads, JSON serialization, regular expressions, third-party libraries, your types outside the core; `lock` | take the result as a parameter, or return a value that describes the effect |
| FP0802 | an asynchronous type or an `async` lambda | await in the shell and pass the plain result |

| ID | On unions and closed classes, the rule reports | Write instead |
| --- | --- | --- |
| FP0403 | a direct subtype of a closed class that is neither `sealed` nor `closed` | add the modifier |
| FP0404 | zero initialization of a union struct whose `Value` is an auto-property | create the union from one of its cases |
| FP0501 | a catch-all in a `switch`: `_`, `var x`, `default:`, `{ }`, a `not` pattern, the base type | one arm or label per case |
| FP0502 | a `switch` statement that leaves a case unhandled | add the missing labels |
| FP0503 | `is` or `as` that picks one case | a `switch` that names every case |

FP0501, FP0502 and FP0503 apply to a closed class when the compiler can list every case for the type being matched.
For a type parameter, the most derived class constraint determines those cases.

| ID | Outside the core, the rule reports | Write instead |
| --- | --- | --- |
| FP0803 | a type that derives from a core class or implements a core interface | keep the implementation in the core, or compose |

| ID | In the source, the rule reports | Write instead |
| --- | --- | --- |
| FP0901 | a switch that turns a rule off for core code: a `#pragma warning disable` that names an `FP` rule, or no rule, over lines of a core type; a `[SuppressMessage]` or `[UnconditionalSuppressMessage]` with an `FP` check id on a core type or inside one, or at assembly or module level where it applies to core code. An attribute's finding has no location, since the attribute would suppress one inside its symbol; the message names its file and line | change the code as the finding says; a rule is switched off in `.editorconfig`, where the owner sees it |

The exact definition of each rule, including the span it reports, is the rule catalog in
[AGENTS.md](https://github.com/ANcpLua/ancplua-fprog/blob/main/AGENTS.md).

## Configure

Change one rule in `.editorconfig`, for example `dotnet_diagnostic.FP0802.severity = none`. `.editorconfig`,
`.globalconfig`, the project files and `Directory.Build.*` hold the owner's switches: a severity, `<NoWarn>`,
`<WarningsNotAsErrors>`, `<TreatWarningsAsErrors>` and the analyzers a project references. FP0901 reports the
switches in the source, `#pragma warning disable` and `[SuppressMessage]`, and leaves these files alone, so review
them after an agent has worked on the repository.

FP0302 accepts a guarded division or index when the code between the test and the use leaves its subjects as they
are, and for the code that a member calls it relies on the rules that report the effects: FP0102, FP0104, FP0105,
FP0201, FP0202, FP0203, FP0801, FP0802 and FP0803. Switching one of them off can leave a guarded use that fails. FP0901 makes
such a switch in the source visible in the core; in `.editorconfig` it is the owner's decision.

`[assembly: SuppressMessage("Functional", "FP0901")]` switches FP0901 off for the whole compilation. This CI step
fails when a C# file holds a string that starts with `FP0901`, the way a `SuppressMessage` names it:

```sh
! git grep -n '"FP0901' -- '*.cs'
```

A library you trust to be pure joins the allowed list, in `.editorconfig` or `.globalconfig`. Each entry is a
namespace or a type name, and a namespace counts with everything below it:

```ini
fprog_pure_apis = NodaTime, LanguageExt
```

The members of a type named there are trusted as a whole: the member table, which lists the framework members that
fail, read a hidden input or change state, covers the .NET framework. `System.Text.Json` and
`System.Text.RegularExpressions` are Shell; a core that serializes or matches by regular expression names them in
`fprog_pure_apis`.

## Build from source

```bash
make tools             # restore the local tools (ReSharper CLI, RefTrace)
make check             # member table, build, tests, InspectCode, RefTrace
python3 demo/count.py  # every rule on a wrong and a correct example
make pack              # artifacts/package/ANcpLua.Fprog.Analyzers.<version>.nupkg
```

`make inspect` prints each InspectCode suggestion, warning and error with its source location and rule ID.
Warnings and errors fail the check. The full report is in `artifacts/inspectcode.sarif`.

[CHANGELOG.md](https://github.com/ANcpLua/ancplua-fprog/blob/main/CHANGELOG.md) lists the changes of each release.

## License

MIT
