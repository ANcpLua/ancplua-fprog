# ANcpLua.Fprog.Analyzers

Roslyn analyzers for C# 15 that check every match over a `union` type or a `closed` class in a project, so that each
case is handled and a case added later is reported. In the types you mark `[Fprog.FunctionalCore]` they also hold the
code to functional rules, pure, immutable and total, and a finding there fails the build.

## Install

```xml
<PackageReference Include="ANcpLua.Fprog.Analyzers" Version="0.19.0" PrivateAssets="all" />
```

The package needs the .NET 11 SDK (11.0.100 or later), whose compiler is Roslyn 5.12. It adds the analyzers and
compiles one marker attribute into your project as an `internal` type: `Fprog.FunctionalCoreAttribute`. The analyzers
find the attribute by its full name, so a copy in any assembly works. To declare your own copy, add
`FPROG_NO_ATTRIBUTES` to `DefineConstants`. With `FPROG_TYPES` in `DefineConstants`, the package also compiles the
`public` types `Fprog.Option<T>` and `Fprog.Result<T, TError>` into the project ("No value").

## Unions

A union is a C# 15 `union` type or a `closed` class or record. The compiler knows its cases and checks a `switch`
expression over it: when a case is added to `Shape` below, `Area` gets CS8509 until it names the new case.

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

The compiler leaves three things open, and the union rules cover them:

- A `switch` statement is unchecked. One that handles `Circle` and forgets `Square` compiles in silence; FP0502
  names the missing case.
- A catch-all hides the cases added later. A `_`, `var x` or base-type arm, or a `default:` label, satisfies the
  compiler, and the next case falls into code written for the others; FP0501 asks for one arm per case, and FP0503
  for a `switch` in place of an `is` or `as` that picks one case.
- The empty union matches no case. For `union Pet(Cat, Dog);`, `default(Pet)` and `new Pet()` hold no case, and a
  switch that names every case throws `SwitchExpressionException` on them; FP0404 reports where such a value is
  created.

The union rules run on every union in the compilation, with or without the attribute below, and report warnings by
default (category `Unions`), so they fit into an existing codebase on install. In `.editorconfig`,
`dotnet_analyzer_diagnostic.category-Unions.severity = error` makes them fail the build ("Configure").

## The functional core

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

The build fails with:

```text
Orders.cs(9,24): error FP0101: 'AddLine' has a void result; return what it computes instead: the new state as a 'with' copy or a new record, a result value for an outcome that can fail, or a Func delegate in place of an Action delegate
Orders.cs(9,76): error FP0104: Leave the data reached from parameter 'lines' unchanged and return a changed copy instead: a 'with' expression for a record, a new immutable collection for elements. Change the return type to include the updated state alongside any computed result, instead of discarding the update.
Orders.cs(11,61): error FP0302: 'First' fails for some inputs; instead of 'First': a list pattern [var first, ..], or FirstOrDefault() over a nullable element type. Return the failure as Fprog.Option<T> or Fprog.Result<T, TError> (which the package compiles into the project that defines FPROG_TYPES) rather than a stand-in value such as 0, "" or an empty collection, and fail the whole result, not each element, when a batch fails on any bad element.
```

The attribute is the opt-in, so the rules it switches on report errors by default (category `Functional`): a finding
in the core fails the build with no further setup. For code that coding agents write and people review, a green
build then means the enabled checks passed. The analyzers trust delegate targets and interface implementations at
the call site. For example, an injected `Func<int>` can read the clock when the core invokes it.

Written as the messages say, the same file is silent. Its project defines `FPROG_TYPES` ("No value" below):

```csharp
using System.Collections.Immutable;
using Fprog;

[assembly: Fprog.FunctionalCore]

public sealed record Order(string Id, ImmutableArray<decimal> Lines);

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
using System.Globalization;
using Fprog;

public static class Values
{
    public static Result<int, string> Share(int total, int parts)
        => parts > 0 ? new Ok<int>(total / parts) : new Error<string>("no parts");

    public static string Show(Option<decimal> first) => first switch
    {
        Some<decimal> line => line.Value.ToString(CultureInfo.InvariantCulture),
        None => "no lines",
    };
}
```

The types are `public` because they cross project boundaries. Define `FPROG_TYPES` in the project that owns the
domain; the projects that reference it, a shell or a test project, use its types and match on them. A second
project that defines `FPROG_TYPES` compiles a second copy, the compiler warns with CS0436, and the two
`Option<T>` types do not convert into each other. Each case wraps its value in a record struct of its own, so
`Option<object>` and `Result<string, string>` still tell their cases apart. `Option<T>` is a custom `[Union]`
struct whose `default` is `None` (with `IsSome`, `Or`, `Map`, `Bind` and `OkOr`, and no `HasValue`), so
`default(Option<int>)` is a valid `None` and does not get FP0404; `Result<T, TError>` provides `Map` and `Bind` and
still gets FP0404 for `default(Result<int, string>)`. `FPROG_TYPES` also provides `Fprog.EquatableArray<T>`, an
immutable value-equatable array whose `default` is empty and that works with collection expressions (`[]`, `[.. x]`)
and positional records without custom `Equals`. FP0103, FP0301, FP0302, FP0303 and FP0405 name the two union types in
their messages.

## Use it with a coding agent

A finding in the core fails the build, so an agent sees it as it sees a compiler error. Tell the agent what the core
is. A block for your repository's `CLAUDE.md` (other agents read the same text from `AGENTS.md`):

```markdown
## Functional core

- Keep the domain logic pure, immutable and total. The domain project carries `[assembly: Fprog.FunctionalCore]`;
  in a project that mixes core and shell code, each core type carries `[Fprog.FunctionalCore]`. Keep these
  attributes in place: removing one takes its code out of the checks. Run the enabled `FP` rules on every build.
  Review callbacks and interface implementations supplied to the core for hidden effects.
- An `FP####` finding says what to write instead. Change the code that way and keep the rule switched on: leave
  `#pragma warning disable`, `[SuppressMessage]` and `<NoWarn>` for `FP` rules out of the source and the project
  files. FP0901 reports the first two in the core and fails the build. Switching a rule off is for the project's
  maintainers to decide, in `.editorconfig`.
- I/O, clocks, randomness, tasks and third-party calls live in the shell: code outside the core. The shell does the
  work and passes plain values into the core.
- Model alternatives as a `union` type or a `closed` record, and match them with a `switch` that names every case.
- Return a value that can be missing as `Fprog.Option<T>` and a result that can fail as `Fprog.Result<T, TError>`.
  The project that owns the domain defines `FPROG_TYPES`; the other projects reference it. A default such as `0`
  or `""` in place of a missing value looks like a real result to the caller and to the rules.
- When a finding looks wrong, show the project's maintainers the code and the message.
```

## Rules

The rules come in two categories. `Unions` holds the rules that run on every union in the compilation; they report
warnings by default, since they also reach code that nobody marked. `Functional` holds the rules that run because of
`[Fprog.FunctionalCore]`: the rules inside the core, FP0803 outside it and FP0901 in the source; they report errors
by default, since the attribute is the opt-in. FP0901 also carries the tag `NotConfigurable`, so
`#pragma warning disable`, `<NoWarn>` and `.editorconfig` leave its findings in place. "Configure" shows how to
raise or lower a category or a rule.

| ID | Category | Severity | On unions and closed classes, the rule reports | Write instead |
| --- | --- | --- | --- | --- |
| FP0403 | `Unions` | Warning | a direct subtype of a closed class that is neither `sealed` nor `closed` | add the modifier |
| FP0404 | `Unions` | Warning | zero initialization of a union struct whose `Value` is an auto-property | create the union from one of its cases |
| FP0501 | `Unions` | Warning | a catch-all in a `switch`: `_`, `var x`, `default:`, `{ }`, a `not` pattern, the base type | one arm or label per case |
| FP0502 | `Unions` | Warning | a `switch` statement that leaves a case unhandled | add the missing labels |
| FP0503 | `Unions` | Warning | `is` or `as` that picks one case | a `switch` that names every case |

FP0501, FP0502 and FP0503 apply to a closed class when the compiler can list every case for the type being matched.
For a type parameter, the most derived class constraint determines those cases.

| ID | Category | Severity | Inside the core, the rule reports | Write instead |
| --- | --- | --- | --- | --- |
| FP0101 | `Functional` | Error | a `void` result: method, operator, local function, delegate | return the new value |
| FP0102 | `Functional` | Error | a hidden input: clock, local time zone, platform, new GUID, current culture, hash code, process-wide or mutable static state, including members that read it without naming it, such as `new DateTimeOffset(dateTime)`, and the enumeration order of a hash set or dictionary whose key hashes differently in each process, such as `string.Join(",", names)` over an `ImmutableHashSet<string>` | take the value as a parameter; the message names the input and what to write. For hash order: sort before the order matters, as in `Order(StringComparer.Ordinal)` or a dictionary's `OrderBy(pair => pair.Key, StringComparer.Ordinal)`, or hold a sorted collection with `StringComparer.Ordinal`; membership, size, set algebra, `Count`, `Sum` and conversion to another hash set stay silent |
| FP0103 | `Functional` | Error | a `ref` or `out` parameter | return `Fprog.Option<T>` or `Fprog.Result<T, TError>` for a value that can be missing or fail, a record otherwise; `in` and `ref readonly` are allowed |
| FP0104 | `Functional` | Error | a write into memory the caller owns | return a changed copy: `with`, an immutable collection |
| FP0105 | `Functional` | Error | a change of state after construction | return a new instance |
| FP0106 | `Functional` | Error | formatting, parsing, comparing, sorting or searching by the current culture, including LINQ to Objects `orderby` on a string key, sorting with `Comparer<string>.Default`, searching a string span with a string as the comparable, and creating a sorted collection of strings without a comparer (`names.ToImmutableSortedSet()`, `ImmutableSortedSet<string>.Empty`, `new SortedSet<string>()`) | pass an explicit culture for formatting and parsing, `StringComparison.Ordinal` for comparison, or `StringComparer.Ordinal` for sorting, binary search and sorted collections, as in `names.ToImmutableSortedSet(StringComparer.Ordinal)` |
| FP0107 | `Functional` | Error | a pointer or `unsafe` code | `Span<T>`, `ReadOnlySpan<T>`, `Memory<T>` |
| FP0201 | `Functional` | Error | a field without `readonly` or `const`, or a primary-constructor parameter that a member writes | `readonly`, and a new instance for a new value |
| FP0202 | `Functional` | Error | a property with a `set` accessor | `init` or get-only, and a `with` copy |
| FP0203 | `Functional` | Error | a mutable collection or writable memory in a field or property of a core type: record, class, struct, interface or static class, instance or static | `ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableDictionary<TKey, TValue>`, a frozen collection; an `ImmutableSortedSet` or `ImmutableSortedDictionary` with `StringComparer.Ordinal` when the order leaves the collection |
| FP0301 | `Functional` | Error | `throw`, a `Throw…` helper, a `[DoesNotReturn]` call | return `Fprog.Result<T, TError>` or `Fprog.Option<T>`, or an error case of a union of your own |
| FP0302 | `Functional` | Error | partial operations: a framework member that fails for ordinary input, such as `Parse`, `Convert.ToInt32(long)`, `First`, `Single`, `new DateTime(y, m, d)`, `new Uri(text)`, `Math.Clamp(v, lo, hi)` with unchecked bounds, `text.Substring(start)` without a length test, `list.Sort()` over a type without `IComparable`, a format from a variable; a dictionary indexer read, an element read or written through an unguarded index, an unguarded integer division, an array created with a size that can be negative, or a downcast | return `Fprog.Option<T>` or `Fprog.Result<T, TError>` for the failing inputs, and reach them with `TryParse`, `TryGetValue`, a list pattern, or a test that rules out the failing arguments, such as `lo <= hi`; the message names the alternative. Constant arguments that work stay silent: `new DateTime(2026, 1, 1)`, `value.ToString("D4", CultureInfo.InvariantCulture)`, distinct constant keys in a dictionary initializer, and so do `Encoding.UTF8.GetString(bytes)` and `path.Substring(path.LastIndexOf('/') + 1)`. For a narrowing integer conversion, check the range before casting |
| FP0303 | `Functional` | Error | `null` or `default` as a result, `T?` in a return type, the `!` operator | `Fprog.Option<T>`, `Fprog.Result<T, TError>`, or a union of your own with an empty case |
| FP0304 | `Functional` | Error | the default `ImmutableArray<T>`, which wraps no array: `default`, `default(ImmutableArray<T>)`, `new ImmutableArray<T>()`, `new()`, also as a parameter's default value | `[]` or `ImmutableArray<T>.Empty`; test a value from outside with `IsDefault` or `IsDefaultOrEmpty` |
| FP0401 | `Functional` | Error | a class or record that is neither `sealed`, `static` nor `closed` | add the modifier |
| FP0405 | `Functional` | Error | a flag tuple in a result type: a tuple with a `bool` and an element of another type, such as `(bool Found, string Name)`, also inside a type argument such as `IEnumerable<(bool, int)>` | `Fprog.Option<T>`, `Fprog.Result<T, TError>` or a union of your own; a record for a `bool` that is data of its own |
| FP0601 | `Functional` | Error | a runtime type test on `object`, `dynamic` or a type parameter; any `dynamic` | a constraint and its member, a function parameter, a union |
| FP0701 | `Functional` | Error | a closure that captures a variable assigned after its declaration or passed by writable reference, including as an extension receiver | capture a local that is assigned once, or pass the value in |
| FP0801 | `Functional` | Error | a shell type: I/O, network, processes, threads, JSON serialization, regular expressions, third-party libraries, your types outside the core; `lock` | mark a pure type of your own `[Fprog.FunctionalCore]`; otherwise keep the member in the core and take the result as a parameter, or return a value that describes the effect |
| FP0802 | `Functional` | Error | an asynchronous type or an `async` lambda | await in the shell and pass the plain result |

| ID | Category | Severity | Outside the core, the rule reports | Write instead |
| --- | --- | --- | --- | --- |
| FP0803 | `Functional` | Error | a type that derives from a core class or implements a core interface | keep the implementation in the core, or compose |

| ID | Category | Severity | In the source, the rule reports | Write instead |
| --- | --- | --- | --- | --- |
| FP0901 | `Functional` | Error | a switch that turns a rule off for core code: a `#pragma warning disable` that names an `FP` rule, or no rule, over lines of a core type; a `[SuppressMessage]` or `[UnconditionalSuppressMessage]` with an `FP` check id on a core type or inside one, or at assembly or module level where it applies to core code. An attribute's finding has no location, since the attribute would suppress one inside its symbol; the message names its file and line. Also a mark of generated code over a declaration that carries `[Fprog.FunctionalCore]` ("Configure" below) | change the code as the finding says; a rule is switched off in the project's `.editorconfig` |

The exact definition of each rule, including the span it reports, is in the rule's file under
[docs/rules](https://github.com/ANcpLua/ancplua-fprog/tree/main/docs/rules).

## Configure

`.editorconfig` sets the severity of a category or of one rule:

```ini
[*.cs]
# Union findings fail the build as well.
dotnet_analyzer_diagnostic.category-Unions.severity = error
# One core rule reports a warning while the code moves into the core.
dotnet_diagnostic.FP0301.severity = warning
```

`dotnet_analyzer_diagnostic.category-Functional.severity = warning` lowers every rule of category `Functional` at
once, apart from FP0901, which stays an error.

Lowering or suppressing FP0102, FP0104, FP0105, FP0201, FP0202, FP0203, FP0801, FP0802 or FP0803 weakens FP0302's
guards, so lowering one of them is a decision about FP0302 too. FP0302 accepts a guarded division or index when the
code between the test and the use leaves its subjects as they are, and for the code that a member calls it relies
on these rules, which report the effects that could change a subject. A guard holds while they stay silent: a
finding of one of them that the build lets pass can leave a guarded use that fails. FP0901 makes a suppression in
the source visible in the core; in `.editorconfig` the decision is the project's.

`.editorconfig`, `.globalconfig`, the project files and `Directory.Build.*` hold the project's switches: a severity,
`<NoWarn>`, `<WarningsNotAsErrors>`, `<TreatWarningsAsErrors>` and the analyzers a project references. FP0901
reports the switches in the source, `#pragma warning disable` and `[SuppressMessage]` (and the marks of generated code
below), and leaves these files alone,
so review them after an agent has worked on the repository.

Generated code holds no findings, core types included: a file the compiler takes as generated by its name (such as
`*.g.cs`), a file with an `<auto-generated>` header comment, `generated_code = true` in `.editorconfig`, and a
declaration marked `[GeneratedCode]`. FP0901 reports such a mark where it covers a declaration that carries
`[Fprog.FunctionalCore]` itself: a `[GeneratedCode]` on that declaration, on a member or nested type inside it, on a
type around it or on the assembly or the module, and the header comment or the generated file name of a file that
holds such a declaration. A type with several partial parts stops `[GeneratedCode]` on itself and on the types around
it; such a mark takes nothing out and is not reported. The finding cannot be switched off, so it stays until the mark
goes. FP0901 leaves alone the output of source generators, which carries the marks but not the attribute, and
`generated_code` in `.editorconfig` or `.globalconfig`, which is the project's switch. Look for these in the same
review: new `generated_code` lines, a `[GeneratedCode]` on a member in the generated part of a partial core type, that
part's header comment or file name, and the marks under `[assembly: Fprog.FunctionalCore]` alone, which still take
code out of every rule without a finding.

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
make check             # member table, docs, build, tests, warnings, RefTrace
python3 demo/count.py  # every rule on a wrong and a correct example
make pack              # artifacts/package/ANcpLua.Fprog.Analyzers.<version>.nupkg
```

`make warnings` runs `ref warnings --gate`: the build and Rider's inspections (`jb inspectcode`) under the shared rule
set of [ANcpLua.NET.Sdk](https://www.nuget.org/packages/ANcpLua.NET.Sdk), which the root `Directory.Build.props`
names as an MSBuild SDK. It prints each warning and error with its source location, rule ID and engine, and any of them fails the
check.

[CHANGELOG.md](https://github.com/ANcpLua/ancplua-fprog/blob/main/CHANGELOG.md) lists the changes of each release.

## License

MIT
