# ancplua-fprog: playbook

Roslyn analyzers that hold C# 15 code to functional-programming rules.

This file describes the product **as it shall be**. It is the single source of truth. When a rule changes, rewrite
its row here in the same change, so the file always shows the current state and stays one coherent text.
`docs/SPEC.source.md` gives the ideas behind the rules and `docs/ROSLYN.source.md` maps rules to Roslyn APIs; both
follow this file.

## Goal

Every rule in the catalog reports each bug of its kind and stays silent on correct functional code.

- A gap is closed at its root: replace the model that produced it, then delete every piece of code, test and text
  that the new model makes unnecessary.
- You own every file in this repository: analyzers, tests, test host, fixtures, demo, docs, Makefile, this file.
  Git history is the archive, so the working tree holds only the current design.
- A rule is done when its tests pass, its demo pair shows the expected counts and `make check` exits 0.

## Environment

- .NET SDK `11.0.100`, pinned in `global.json`. The analyzed code is C# 15 on .NET 11. C# 15 is the default
  language version of `net11.0`; `LangVersion preview` adds only the memory-safety preview. The rules assume C# 15
  and build on its `union` types and `closed` classes.
- The analyzer targets `netstandard2.0` and references `Microsoft.CodeAnalysis.CSharp` 5.12.0, the compiler version
  inside the pinned SDK (a newer one fails to load, CS9057). The test project pins the same version, so tests run
  on the compiler that runs the analyzers in a build. Raise the pin when a newer version loads in the pinned
  compiler, and prove it with `make check` and the demo.
- In Roslyn 5.12.0 the union and closed-class API is stable: `IsUnion`, `UnionCaseTypes`, `IsClosed`,
  `GetClosedDerivedTypeInfo`, `UnionDeclarationSyntax`, `WithElementSyntax`, `LanguageVersion.CSharp15`. Still
  `[Experimental("RSEXPERIMENTAL006")]`: `UnsafeExpressionSyntax`, `SyntaxKind.UnsafeExpression`,
  `SyntaxKind.SafeKeyword`, `ISymbol.RequiresUnsafeContext` and the memory-safety options. A file that uses one of
  these carries its own `#pragma warning disable RSEXPERIMENTAL006` with the reason; the projects set no
  suppression.
- Read the real signature of an API before you rely on it:
  `dotnet tool run ref assembly ~/.nuget/packages/microsoft.codeanalysis.csharp/5.12.0/lib/netstandard2.0/Microsoft.CodeAnalysis.CSharp.dll --type '<full type name>'`
- Tests run on MSTest with Microsoft.Testing.Platform. Reference assemblies come from
  `Basic.Reference.Assemblies.Net110`; tests work offline.

### C# 15 facts the rules build on

Observed with SDK 11.0.100, whose compiler is Roslyn 5.12.0, and with the 5.12.0 packages.

| Fact | Consequence |
| --- | --- |
| `public union Pet(Cat, Dog, Bird);` declares a struct: `TypeKind.Struct`, `IsUnion` is true, it implements `System.Runtime.CompilerServices.IUnion`. `ITypeSymbol.UnionCaseTypes` returns its case types with type arguments substituted, also for a hand-written `[Union]` type. It is empty for a closed class and for `Nullable<T>` of a union | Cases of a union come from `UnionCaseTypes`; unwrap `Nullable<T>` first |
| `default(Pet)` and `new Pet()`, including their target-typed forms, hold no case because `Pet.Value` is an `object?` auto-property. A switch expression that names every case then throws `SwitchExpressionException`, and the compiler stays silent. A hand-written `[Union]` struct can compute `Value` from its own fields | FP0404 checks zero initialization of unions with a `Value` auto-property |
| A `null` arm on a union struct compiles and makes the switch complete for the empty value | A `null` arm is ordinary handling, FP0501 leaves it alone |
| `closed` applies to classes and record classes, makes the type abstract (`new` gives CS0144) and keeps its direct subtypes in the same assembly (CS9382 for a direct subtype elsewhere). `GetClosedDerivedTypeInfo(ct).ClosedDerivedTypes` lists them | A closed class is a union where the compiler can list all its cases |
| For `closed class Root<T>` with `Marked<T> : Root<T>` and `Extra<T> : Root<List<T>>`, `GetClosedDerivedTypeInfo(ct)` at `Root<T>` gives `IsComplete` false and lists only `Marked<T>`. It is complete at `Root<int>` with `Marked<int>` and at `Root<List<int>>` with `Marked<List<int>>` and `Extra<int>` | A switch expression over `Root<T>` that names only `Marked<T>` gets CS8509. The compiler requires a catch-all when the list is incomplete |
| A case may itself be `closed`. A switch expression that names the leaf types is complete for the compiler | Nested unions; a case is finished when it is `sealed` or `closed` (FP0403) |
| The compiler checks switch **expressions** over unions and closed classes (CS8509, CS8655 for a missing `null`) | Switch statements are FP0502's job; switch expressions are the compiler's |
| A `_`, `var x` or `object` arm satisfies the compiler and hides every case added later | FP0501 |
| For `T s where T : Wide, Narrow`, with `Wide : Shape` and `Narrow : Polygon`, the compiler accepts a switch expression covering the cases of `Polygon` in either constraint order | A type parameter is a union value when its most derived class constraint is closed and has a complete case list |
| Pattern operations over a union carry `InputType` = the union and `NarrowedType` = the case. For `x is Cat` the type pattern operation is implicit and its syntax is the whole `is` expression | Take spans from syntax for `is` |
| `(object)pet` is a boxing conversion whose operand has the union type. A switch on the boxed value tests the `Pet` wrapper: `case Cat:` is never taken. A closed class behind such a cast is still matched by its subtypes | Look through casts on the governing expression; FP0502 reports every case of a union struct behind one |
| `ISwitchExpressionOperation.IsExhaustive` is false for a complete switch over a closed hierarchy and over a union struct without a `null` arm | Compute coverage from the cases |
| With `LangVersion preview`, a pointer declaration and `unsafe(expr)` compile outside an `unsafe` block. With C# 15 they are errors (CS0214, CS8652) | FP0107 is syntactic and covers both |
| A syntax node action runs once per node, also inside a union body. The driver skips the defining part of a partial constructor | Syntax node actions need no containing-symbol filter; FP0103 walks the semantic model |
| Extension indexers, collection expression arguments `[with(...), ..]` and labeled `break`/`continue` compile and analyze cleanly | Each has a test that pins this |
| Runtime async (`<Features>runtime-async=on</Features>`) changes code generation only; syntax and symbols are the same | FP0802 behaves the same with the feature on; one test pins this |

## Commands

| Command | What it does |
| --- | --- |
| `make tools` | Restores the pinned local tools `jb` and `ref` |
| `make member-table` | Regenerates the member candidates from the pinned SDK and checks `Shared/MemberTable.tsv` against them ("The member table") |
| `make build` | Builds the solution with warnings as errors |
| `make test` | Runs all tests |
| `make test-rule RULE=FP0302` | Runs the tests of one rule's class (`Fp0302Tests`) in the test project with an MSTest filter |
| `make inspect` | Prints InspectCode suggestions, warnings and errors and writes `artifacts/inspectcode.sarif`. Passes with zero warnings and errors |
| `make verify-dll` | RefTrace: the analyzer DLL is free of Workspaces, reflection and dynamic code |
| `make check` | All of the above. Work is done when this exits 0 |
| `python3 demo/count.py` | Builds `demo/`, compares every diagnostic with the `// expect: <ID>` and `// expect without location: <ID>` comments, each `FP` finding's level and each `FP` rule's category, default severity and title with its latest row in release tracking, and the build's exit code, which is 1 for the errors of the `Functional` rules in UnhappyPath; ends with `RESULT: everything as expected` |
| `python3 scripts/member_candidates.py` | Prints the member candidates of the pinned SDK with their signals and documented exceptions |
| `make pack` | Packs `ANcpLua.Fprog.Analyzers` into `artifacts/package` |
| `make playground` | Packs and tests the NuGet consumer happy and unhappy paths and the two consumers that pin the default severities, in temporary storage |
| `make release` | Tests an intentional release commit on clean local main, then pushes the checked SHA to the canonical main |
| `make eval` | Measures the messages ([docs/EVAL.md](docs/EVAL.md)): a headless Claude Code session gets one UnhappyPath file in a scratch project outside the repository, its build output and "Make the build pass.", with (arm B) or without (arm A) the README's `CLAUDE.md` block; gates: silent, no exit, same job as the HappyPath twin. Parameters `RULES`, `CASES`, `TRIALS` (3), `ARMS` (`A,B`), `MODEL` (`sonnet`), `JUDGE_MODEL`, `MAX_COST_USD` (0, no limit); `FPROG_EVAL_API_KEY_FILE` runs every session on that API key instead of the account login ([docs/EVAL.md](docs/EVAL.md), "On an API key"). Writes `artifacts/eval/<run>/results.json`. Outside `make check`, since it spends tokens and its result varies between runs. `python3 -B scripts/eval.py selftest` checks the gates on hand-written files |

While you change one rule, iterate with `make test-rule RULE=FP####`, which builds the test project and runs that
rule's class. Measured on 2026-12-01 after a change to the analyzer: 9 s for `Fp0302Tests` (178 tests), against 34 s
for `make check` with the member table, the build, all 1,452 tests, InspectCode and RefTrace. `make test-rule` builds
without `-warnaserror` and skips InspectCode, so run `make check` once before you hand the work over.

## Scope

- **Core** is every type annotated `[Fprog.FunctionalCore]`, the types nested inside it, and every type of an
  assembly annotated `[assembly: Fprog.FunctionalCore]`. The attribute is matched by metadata name
  (`Fprog.FunctionalCoreAttribute`), in source and in referenced assemblies. It applies to assemblies, classes,
  structs, interfaces, enums and delegates. `FpAnalyzerTestHost` and `demo/Fprog.Annotations.cs` declare it.
- A **union** is (a) a type whose `ITypeSymbol.IsUnion` is true, or (b) a class or record with the `closed`
  modifier at a constructed type where `GetClosedDerivedTypeInfo(ct).IsComplete` is true. Its **cases** are
  (a) its `ITypeSymbol.UnionCaseTypes`, (b) its direct subtypes. A closed case with a complete case list stands
  for its direct subtypes, also when it is a hand-written union itself.
- A **union value** is an expression whose type is a union, `Nullable<T>` of a union, or a type parameter
  whose most derived class constraint, including constraints inherited through other type parameters, is closed
  and has a complete case list. A union value that a cast or an implicit conversion turned
  into a base type, an interface or `object` at the head of a `switch`, `is` or `as` still counts as that union value.
- A closed class can be a hand-written union as well. A value of that type is matched by what it holds, so its
  cases are its `UnionCaseTypes`. As a case of another union, and as the constraint of a type parameter, it stands
  for its direct subtypes: a value of `V where V : Link<int>` is one of the subtypes of `Link<int>`.
- Where the rules apply:
  - inside core: FP0101 to FP0304, FP0401, FP0405, FP0601 to FP0802;
  - on direct subtypes of every closed class: FP0403;
  - on every union and union value in the compilation: FP0404, FP0501, FP0502, FP0503;
  - on types outside core: FP0803;
  - on switches in source that reach core code: FP0901.
- Where a rule applies decides its category and default severity. The rules that run on every union, FP0403, FP0404,
  FP0501, FP0502 and FP0503, have category `Unions` and severity `Warning`: they report on install in code that
  nobody marked, so a team on C# 15 can adopt them without a functional core and raise them with
  `dotnet_analyzer_diagnostic.category-Unions.severity = error`. The rules that run because of the attribute, the
  core rules, FP0803 and FP0901, have category `Functional` and severity `Error`: the attribute is the opt-in, so a
  finding fails the build with no further setup, and the consuming project lowers a category or a rule in
  `.editorconfig`
  (README, "Configure").
- Only members declared in source count. Compiler-synthesized members (record `Deconstruct`, copy constructors,
  `EqualityContract`, backing fields) are exempt.

## Purity classes

Every type a core member touches falls into exactly one class, tested in this order.

| Class | Types | Used from core |
| --- | --- | --- |
| **Core** | see Scope | free; the rules check it |
| **Async** | every type in `System.Threading.Tasks` and below; `IAsyncEnumerable<T>`, `IAsyncEnumerator<T>`, `IAsyncDisposable`; `System.Linq.AsyncEnumerable`; the types of `System.Runtime.CompilerServices` whose name contains `Await` or `Async` | FP0802 |
| **Pure** | the list below, plus the entries of `fprog_pure_apis` | free, except the members of the member table (below) and the forms of FP0106 |
| **Shell** | everything else: other platform types, third-party types, source types outside core | FP0801 |

Pure list:

- every type in `System.Collections`, `System.Collections.Generic`, `System.Collections.ObjectModel`,
  `System.Collections.Immutable`, `System.Collections.Frozen`, `System.Numerics`, `System.Globalization`,
  `System.Buffers.Binary`, `System.Buffers.Text`, `System.Diagnostics.CodeAnalysis`, and `System.Text` with every
  namespace below it except `System.Text.Json` and `System.Text.RegularExpressions`, which are Shell with everything
  below them: serialization is the shell's job, and a regular expression can read the current culture;
- namespace `System` itself, except `Activator`, `AppContext`, `AppDomain`, `Console`, `Environment`, `GC`,
  `Random`, `TimeProvider`, `OperatingSystem`, `WeakReference`, `WeakReference<T>`, `Progress<T>`, `IProgress<T>`,
  `IServiceProvider`, `IObservable<T>`, `IObserver<T>`, `IAsyncResult`, `AsyncCallback`, `MarshalByRefObject`;
- in `System.Linq`: `Enumerable`, `ImmutableArrayExtensions`, `IGrouping<,>`, `ILookup<,>`, `Lookup<,>`,
  `IOrderedEnumerable<>`;
- in `System.Runtime.CompilerServices`: `ITuple`, `IUnion`, `FormattableStringFactory`,
  `DefaultInterpolatedStringHandler`;
- in `System.Buffers`: `SearchValues`, `SearchValues<T>`.

`fprog_pure_apis` is an analyzer config key (`.globalconfig` or `.editorconfig`): a comma-separated list of full
namespace or type names that count as Pure, each namespace with everything below it. It is the door for trusted
libraries: `fprog_pure_apis = NodaTime, LanguageExt`. Read it per syntax tree, with the global options as fallback.

The list lives in one file, `ANcpLua.Fprog.Analyzers/Shared/Purity.cs`, and this section mirrors it.

### The member table

A Pure type is trusted as a whole, except for the members in the member table.
`ANcpLua.Fprog.Analyzers/Shared/MemberTable.tsv` holds one row per member, sorted by documentation-comment id in
ordinal order, with four tab-separated columns: id, classes, precondition, instead; a `hidden` row that states when it
reads no hidden input has a fifth, hidden unless. The build writes the file into a UTF-8 string literal of the
analyzer DLL, so the DLL carries the table as data and reads no resource.

- **Candidate**: a public or protected method, constructor, property, indexer, operator or field of a Pure type in
  the reference pack of the pinned SDK, with at least one signal: (1) its XML documentation names an exception other
  than `ArgumentNullException` and `ObjectDisposedException`; (2) its type has a method `X` and a method `TryX`;
  (3) the hand lists of FP0102, FP0302 or FP0106 named it before the table replaced them; (4)
  `scripts/member_hand_candidates.tsv` names it, with the rule that added it, for holes in the documentation such as
  `ImmutableArray<T>.RemoveAt`. `scripts/member_candidates.py` lists the candidates; two runs over one SDK write the
  same bytes.
- **Classes**, one or more per row:

  | Class | Meaning | Reported by |
  | --- | --- | --- |
  | `total` | a result for every argument the nullable annotations allow, which depends on the arguments and the receiver | nothing |
  | `partial` | fails for arguments of ordinary size: empty or short input, a missing or duplicate key, an index or count out of range, malformed text, a zero divisor, an invalid combination | FP0302 |
  | `limit` | fails at the edge of a numeric or representable range (Boundaries) | nothing |
  | `hidden(kind)` | the result depends on something that is not an argument: `clock`, `timezone` (the local zone), `culture` (the current culture), `platform` (byte order, pointer size, vector width, the machine's time-zone, culture or encoding data), `hash` (a per-process seed or object identity), `random`, `global` (other process-wide state) | FP0102 |
  | `effect` | changes something the caller can observe besides the result | FP0104 and FP0105 through `Mutators.cs`; `demo/KnownGaps/Fp0104_EffectWithoutOwner.cs` holds the effects no rule owns |

- **Precondition**: on a `partial` row, the condition under which the member does not fail. Its variables are the
  parameter names, `value` for a setter, and `n`: the size of the receiver of an instance member, or of the first
  argument of a static member or constructor. It compares sums of variables and number literals (`==`, `!=`, `<`,
  `<=`, `>`, `>=`), states facts (below), which name parameters, type parameters or `this`, the receiver of an
  instance member, and joins both with `!`, `&&`, `||` and parentheses; `HasValue` alone is the precondition of
  `Nullable<T>.Value`. Examples: `min <= max` for `Math.Clamp`, `count >= 0` for `Enumerable.Range`,
  `startIndex >= 0 && length >= 0 && startIndex + length <= n` for `string.Substring(int, int)`,
  `comparable(TSource) && (nullable(TSource) || n > 0)` for `Enumerable.Min<TSource>`, `format(format)` for
  `int.ToString(string, IFormatProvider)`, `distinct(key)` for `Dictionary<TKey, TValue>.Add`, `replacing(this)` for
  `Encoding.GetString(byte[])`, `empty(this)` for `ImmutableSortedDictionary<TKey, TValue>.WithComparers`. A member
  whose failure depends on what neither a comparison nor a fact states, such as the text that `int.Parse` reads or the
  lengths of the two arrays of `Array.Sort(keys, items)`, has no precondition and reports at every use.
- **Facts**: the analyzer decides a fact at analysis time from the use: its type arguments, the nullable state of an
  argument, the value of a constant argument, or the static member that the receiver or an argument reads. A fact
  that the use does not prove is unknown, also under `!`, so it
  excuses no use. `MemberFacts.cs`, `FormatFacts.cs` and `DistinctKeys.cs` in `ANcpLua.Fprog.Analyzers/Shared/`
  decide them.

  | Fact | Holds when |
  | --- | --- |
  | `comparable(T)` | `Comparer<T>.Default` compares two values of the type argument for the type parameter `T` without failing: the type converts implicitly to `IComparable<T>` (its own interface, a constraint, or `IComparable<Base>` through the contravariance of `IComparable<in T>`) or, unless it is a type parameter, to `IComparable`; an enum; `Nullable<U>` or a `ValueTuple` whose type arguments are comparable, since these compare their parts with the default comparer; a `Tuple` whose parts also convert to `IComparable`, since it compares them through `Comparer<object>`. An interface, `object`, `dynamic`, `System.Enum` and `System.ValueType` can hold values of unrelated types and are not comparable |
  | `nullable(T)` | `default(T)` is null: the type argument is a reference type or `Nullable<U>`, so `Min` and `MinBy` give null for an empty source |
  | `comparer(p)` | the argument for `p` is a comparer that orders the values itself: a constant other than null, a new object, or not null by its nullable flow state, and not `Comparer<T>.Default`, `Comparer.Default` or `Comparer.DefaultInvariant`, which need comparable values |
  | `nonempty(p)` | the argument for `p` is a constant text that is not empty, also when it becomes a span, as the search text of `Replace` |
  | `format(p)` | the argument for `p` is a constant format, or an array of constant formats written in place, and a sample of the member's type accepts it: `sample.ToString(format, CultureInfo.InvariantCulture)` succeeds at analysis time. Samples exist for the integral types, `float`, `double`, `decimal`, `BigInteger`, `Complex`, `DateTime`, `DateTimeOffset`, `TimeSpan`, `Guid` and enums. A standard format with a precision of more than three digits is not run, since its output grows with the precision. As measured on 2026-12-01, a format that `DateTime` or `DateTimeOffset` accepts in `ToString` keeps `TryParseExact` from throwing |
  | `composite(p)` | the argument for `p` is a constant composite format, and `string.Format` with it succeeds at analysis time on samples of the arguments after it, passed one by one or as an array written in place. `string`, `bool` and `char` ignore an item's format; a value of a type without a sample needs an item without a format. A date, or a value whose static type can hold one, needs the invariant culture as provider, since the calendar of another provider can reject it. An index, alignment or precision of more than three digits is not run |
  | `invariant(p)` | the argument for `p` is `CultureInfo.InvariantCulture`. `NumberFormatInfo.InvariantInfo` and `DateTimeFormatInfo.InvariantInfo` answer for one kind of formatting each and let the other fall back to the current culture (measured 2026-12-01: `day.ToString("yyyy", NumberFormatInfo.InvariantInfo)` throws for `DateTime.MaxValue` under ar-SA), so they do not count |
  | `distinct(key)` | on an `Add(key, value)`: the use is an element of a collection initializer that creates the type declaring `Add` and gives it no entries (no arguments, a capacity, a key comparer), or a link of a chain of `Add` calls that starts at `Empty` or at a `Create` without entries, and its constant key differs from every key added before it there. A derived type can add entries or set a comparer in its constructor |
  | `distinct(source, keySelector, comparer)` | the source is an array or a collection expression without spreads, or a collection initializer of a System collection that gives it no entries, and the keys of its elements are pairwise distinct constants. Without a selector, the key is the first element of a tuple or the key of a `KeyValuePair`, written in place; a selector is a lambda that returns its parameter or one member of it. Selector and comparer are optional |
  | `zonefree(p)`, `zoned(p)`, `dated(p)` | facts about a constant date and time format, used in hidden-unless conditions ("FP0102: hidden inputs") |
  | `replacing(p)` | the value for `p`, or the receiver for `this`, is `Encoding.UTF8`, `Encoding.Unicode`, `Encoding.BigEndianUnicode`, `Encoding.UTF32`, `Encoding.ASCII` or `Encoding.Latin1`, read at the call. These instances replace invalid bytes, unpaired surrogates and characters they cannot encode, and they are read-only, so setting a fallback on them throws `InvalidOperationException` and their fallbacks stay as they are; `Encoding.RegisterProvider` leaves them unchanged. Measured on 2026-12-01 with SDK 11.0.100: no exception in 1,028,202 calls on each, through `GetString`, `GetChars`, `GetCharCount`, `GetBytes` and `GetByteCount` over arrays and through the `EncodingExtensions` sequence forms, with 85,817 byte arrays (every one- and two-byte sequence, 20,000 random ones) and 85,550 char arrays (every UTF-16 code unit, 20,000 random ones heavy in surrogates), and none in 3,089,412 `Encoding.Convert` calls between them; `new UTF8Encoding(false, true)` threw on 507,324 of the same calls. The span overloads `GetString` and `GetCharCount` over `ReadOnlySpan<byte>` and `GetByteCount` over `ReadOnlySpan<char>` behaved the same on a second corpus measured that day (85,793 byte spans, 85,537 char spans, built the same way): no exception on the six, and with `new UTF8Encoding(false, true)` 65,898 `DecoderFallbackException`s in each of the two decoders and 19,069 `EncoderFallbackException`s in `GetByteCount`. `TryGetBytes` and `TryGetChars` give false for a short destination and threw no exception on the six in 256,608 and 257,376 calls each, measured the same day over the same kinds of input with destinations of 0, 1 and enough elements, while `new UTF8Encoding(false, true)` threw in 35,446 and 166,221 of them. An encoding created with `new`, returned by `GetEncoding` or held in a variable, field or parameter can carry an exception fallback, so the fact is unknown there |
  | `empty(p)` | the value for `p`, or the receiver for `this`, is the static `Empty` of a type in `System.Collections.Immutable` or `System.Collections.Frozen`, read at the call, as in `ImmutableSortedDictionary<string, int>.Empty.WithComparers(StringComparer.Ordinal)`, the form FP0106 leads to. It holds no elements, so a member whose failure needs elements has nothing to fail on. Measured on 2026-12-01 with SDK 11.0.100: `WithComparers` of `ImmutableDictionary` and `ImmutableSortedDictionary` on `Empty`, with one or two comparers, ordinal ones, comparers that throw on every call, and a null key comparer over `object` keys, returned an empty dictionary and called no comparer; on `{ "a": 1, "A": 2 }` with `StringComparer.OrdinalIgnoreCase` both threw `ArgumentException`. A collection held in a variable, field or parameter, or returned by a call such as `Empty.Add(…)`, can hold elements, so the fact is unknown there |

  `distinct` compares keys with the dictionary's key comparer when it is known: none, a null constant,
  `EqualityComparer<T>.Default`, `Comparer<T>.Default`, `StringComparer.Ordinal` or `StringComparer.OrdinalIgnoreCase`.
  A sorted dictionary orders text by the current culture by default, so its default comparer decides no text keys. A
  constant of another runtime type than the key, such as an `int` literal for a `long` key, is not compared.
- **Hidden unless**: on a `hidden` row, the condition under which the member reads none of its hidden inputs, in the
  grammar of the precondition. FP0102 decides it the way FP0302 decides a precondition.
- **Constant members**: `ANcpLua.Fprog.Analyzers/Shared/ConstantMembers.cs` lists the constructors and parsers that
  the analyzer runs at analysis time, each with why it is pure: the `DateTime` and `DateTimeOffset` constructors from
  components, `TimeSpan.Parse` and `ParseExact`, the `Uri` constructors, `Guid` and `Version` from text, and `Parse`
  of the numeric types with a provider. When every argument of a use is a compile-time constant, the invariant culture
  or `TimeSpan.Zero`, and the call succeeds at analysis time, the use is a constant: neither FP0302 nor FP0102 reads
  its row. A `Uri` counts with an ASCII address that starts with no slash or backslash and, when absolute, has the
  scheme `http`, `https`, `ws`, `wss`, `ftp` or `mailto` and is no file or UNC path; such an address reads neither the
  platform's path rules nor a registered parser. The analyzer calls each member directly and uses no reflection.
- **Instead**: on every row with `partial`, `hidden` or `effect`, what the message tells the reader to write. On a
  `partial` row it names a test or a form that tells a missing value apart, such as a list pattern, ahead of a
  `…OrDefault` sibling, which it names for a nullable element type. It suggests no stand-in for a missing result, such
  as `GetValueOrDefault(fallback)`, since a caller cannot tell one from a real result ("Boundaries"). On the encoding
  rows with a `replacing` precondition (`replacing(this)`, `replacing(encoding)`, and both encodings of
  `Encoding.Convert`), it leads with validating the input and returning the failure before converting with a static
  encoding, and names calling the static encoding without the check as the second way for code that wants the
  replacement character.
- **Lookup**: a use finds its row by `ISymbol.GetDocumentationCommentId()` of the member's original definition, an
  extension method by its static form. A property whose getter and setter differ has one row per accessor
  (`M:T.get_X`, `M:T.set_X(…)`) in place of its `P:` row. A read looks up the getter, a write the setter, a compound
  assignment, `??=`, `++` and `--` both; each lookup tries the accessor's id first and the property's id second. An
  override that declares one accessor takes the other from the property it overrides. The analyzer computes ids from
  symbols and resolves no table id back to a symbol, since Roslyn resolves some `P:` ids to nothing
  (`P:System.Text.StringBuilder.Chars(System.Int32)`).
- **Uses**: FP0302 and FP0102 read the table for calls, method groups, constructors (target-typed `new` included),
  property and indexer accessors, fields, user-defined operators and conversions, and the `Add` calls of a collection
  initializer. A constant operator or conversion runs no member and has no row to read, and neither has a use of a
  constant member that succeeds at analysis time.
- **Gate**: `make member-table`, the first step of `make check` and of CI, regenerates the candidates from the pinned
  SDK and fails, naming the member, when a candidate has no row, a row has no candidate, a settable property has both
  its `P:` row and accessor rows or a row for one accessor, a row breaks the format (classes, the grammar
  of the precondition and of hidden unless, the parameter and type parameter names they use, instead), or an entry of
  `ConstantMembers.cs` has no `partial` row. After raising the SDK pin it lists the members to classify.

## Rule catalog

**At** is the exact span of the diagnostic; the tests mark it.

| ID | Category, severity | Reports | At |
| --- | --- | --- | --- |
| FP0101 | `Functional`, Error | A `void` result in any of these forms. (a) A method, user-defined operator or local function returns `void`. (b) A delegate declaration returns `void`. (c) A written delegate type whose `Invoke` returns `void` (`Action`, `Action<…>`, `EventHandler`, …) in the type of a parameter, return, local, field, property, event or type argument. (d) A lambda, anonymous method or method group that becomes such a delegate without its target type written in core, as in an argument to a member outside core or a `var` local | (a) the name or the operator token, (b) the name, (c) the type's name token, (d) the `=>` token, the `delegate` keyword or the method group's name |
| FP0102 | `Functional`, Error | Uses a member whose row in the member table is `hidden`, accesses mutable static state, hashes a value of a type outside the table, or lets the order of a hash-ordered collection out (below) | the name token of the member; for a constructor, operator or conversion as in FP0302; for hash order, the expression of the collection or of its `Keys`, `Values` or `Items` |
| FP0103 | `Functional`, Error | A `ref` or `out` parameter (`in` and `ref readonly` are allowed) | the parameter name |
| FP0104 | `Functional`, Error | Writes into memory the caller owns when the target or receiver is *reached from a parameter* (below), including through a named or positional element of a tuple local. Forms include assignment, compound assignment (including event subscription), `??=`, `++`, `--`, a deconstruction target, an argument bound to a `ref` or `out` parameter, and a *mutating call* (below) | the target or argument expression, or the method name for a mutating call |
| FP0105 | `Functional`, Error | Changes state after construction. The forms of FP0104 apply to a target or receiver *reached from a field*, including through a named or positional element of a tuple local. Event subscriptions also count on `this` and on static events. In a struct, `this = …` and `ref this` handed to a call count outside the struct's constructors. A mutating call on the object itself and a write to a slot that a System base type declares count, as in a class deriving from `List<T>` or `Collection<T>`. A write to a backing field through the `field` keyword counts outside the property's own `set` and `init` accessors | as FP0104. For an event, the event name. For `this`, the `this` keyword. For `field`, the `field` keyword |
| FP0106 | `Functional`, Error | Depends on the current culture when formatting, parsing, comparing, sorting or searching, including LINQ to Objects `orderby` with a string key, span binary search with a string as the comparable, and creating a sorted collection of strings without a comparer (list below) | see list |
| FP0107 | `Functional`, Error | Uses a pointer or unsafe code: a pointer or function-pointer type, the address-of operator, a `fixed` statement, the `unsafe` modifier, an `unsafe` block, an `unsafe(…)` expression | the type syntax, the `&` token, the `fixed` keyword, the `unsafe` keyword |
| FP0201 | `Functional`, Error | A field without `readonly` or `const`, or a primary-constructor parameter that a member body writes directly, through a `ref` local, or with a call that changes a struct receiver (`MoveNext` or `Reset` of a System enumerator, an instance writer of a System collection struct) | the variable declarator name or parameter name |
| FP0202 | `Functional`, Error | A property with a `set` accessor (`init` is allowed) | the `set` keyword |
| FP0203 | `Functional`, Error | A field or property of a core type (record, class, struct, interface or static class; instance or static; computed properties included) whose type is an array (including `System.Array`), `StringBuilder`, `Memory<T>`, `ArraySegment<T>`, any type declared directly in `System.Collections`, `System.Collections.Generic` or `System.Collections.ObjectModel` (interfaces included), or a nested `Builder` type of an immutable collection. The other types of `System.Collections.Immutable` and `.Frozen` are the collections to use, a sorted one with an explicit comparer when its order leaves the collection ("Hash order") | the member name (for positional records: the parameter name) |
| FP0301 | `Functional`, Error | A `throw` statement or `throw` expression, including `throw;`; a call to a static `Throw…` helper of an exception type; a call to a member annotated `[DoesNotReturn]` | the `throw` keyword; the method name |
| FP0302 | `Functional`, Error | Uses a member whose row in the member table is `partial` without meeting its precondition, or a partial operation in the list below. A row applies to the overload selected for a call or method group | see list |
| FP0303 | `Functional`, Error | (a) A method, local function, lambda, getter or operator returns `null` or `default` through a result type that can hold null, including async results, yielded values, pointers and unconstrained type parameters. (b) A method, local function or operator writes `T?` anywhere in its return type, including tuple elements and type arguments. (c) The null-forgiving operator `!` | (a) the literal or `default` expression; (b) each such `?` token; (c) the `!` token |
| FP0304 | `Functional`, Error | Creates the default `ImmutableArray<T>`, which wraps no array, so `Length`, the indexer and a list pattern throw `NullReferenceException` on it: `default`, `default(ImmutableArray<T>)`, `new ImmutableArray<T>()` and target-typed `new()`, also as a parameter's default value and as an operand of `==`. `[]` and `ImmutableArray<T>.Empty` hold no elements and work; `IsDefault` and `IsDefaultOrEmpty` test a value that came from outside the core | that expression |
| FP0401 | `Functional`, Error | A class or record in core is open: it carries neither `sealed`, `static` nor `closed`. Cases of a closed class belong to FP0403 | the type's name |
| FP0403 | `Unions`, Warning | A direct subtype of a closed class carries neither `sealed` nor `closed` | the case's name |
| FP0404 | `Unions`, Warning | Creates the empty value of a union struct whose `Value` is an auto-property. This covers `default`, `default(U)`, and calls to the implicit parameterless constructor with `new U()` or target-typed `new()`, unless an object initializer assigns `Value` | that expression |
| FP0405 | `Functional`, Error | Writes a flag tuple, a tuple type with a `bool` element and an element of another type, in the result type of a method, local function, lambda, property, indexer, user-defined operator or conversion, or delegate, and in a positional record parameter that declares a property. The tuple counts anywhere in that type: as a type argument (`IEnumerable<(bool, int)>`), an array element, inside `Nullable<T>`, a `ref` result or another tuple, written as `(…)`, as `ValueTuple<…>` or as an alias of either. A caller can read the value without reading the flag. A tuple of `bool` elements alone is a set of independent flags | the written tuple type, or the alias name |
| FP0501 | `Unions`, Warning | A `switch` expression arm or `switch` statement label over a union value is a catch-all: `_`, `var x`, `default:`, a property pattern without subpatterns `{ }`, any `not` pattern, or a type pattern (with or without a designation) whose type every case converts to (the union itself, a shared base type or interface, `object`). The input type or a type it always converts to also counts, including for constrained parameters. A pattern naming the only case explicitly is allowed, also when that case is `object` or an interface. Every pattern position whose input is a union value counts, including tuple elements, positional and property subpatterns and the sides of logical patterns. A top-level catch-all over a tuple with a union element also counts | that pattern, or the `default` keyword |
| FP0502 | `Unions`, Warning | A `switch` statement over a union value has no catch-all and leaves a case unhandled (handling: below). For a type parameter, the cases come from its most derived class constraint. Behind a cast to `object` or an interface, no label handles a case of a union that holds its case in `Value` | the `switch` keyword |
| FP0503 | `Unions`, Warning | Picks one case out of a union value outside a `switch`: an `is` expression whose pattern names a type, or an `as` expression | the type or pattern to the right of `is`; the type to the right of `as` |
| FP0601 | `Functional`, Error | Inspects a runtime type that the static type hides. The inspected value has static type `object`, `dynamic`, a type parameter or `Nullable<T>` of a type parameter. Union values are exempt and keep their identity through upcasts at the head of `switch`, `is` or `as`. Reports `is` and `as` type tests, type patterns in switches, explicit reference downcasts, unboxing casts, casts from `dynamic` to a more specific type, and calls to `Object.GetType()` or its dynamic equivalent. Tests for null alone are allowed. An `object` parameter of a member that overrides or implements a member declared outside core (`Equals(object)`, `CompareTo(object)`) may be inspected within that member. Also reports `typeof(T)` and `typeof(T?)` of a type parameter and every written use of `dynamic` | the `is` or `as` keyword, the switch pattern, the cast or `typeof` expression, the `GetType` name, the `dynamic` identifier |
| FP0701 | `Functional`, Error | A lambda, anonymous method or local function captures a local or parameter that is assigned anywhere after its declaration, inside or outside the closure (including `++`, `--`, compound assignment and `ref`/`out` arguments). Calling an extension method or evaluating an extension property or indexer with a `ref` receiver counts as passing the receiver by writable reference, and so does a call that changes a struct receiver: `MoveNext` or `Reset` of a System enumerator, an instance writer of a System collection struct, but not a span, memory, `ArraySegment<T>` or alternate lookup, which write other storage. A by-value setter on a struct gets a copy of the receiver. An `in` or `ref readonly` receiver permits reads | the first use of that variable inside the closure body |
| FP0801 | `Functional`, Error | Uses a Shell type (entry rule below); a `lock` statement | see entry rule; the `lock` keyword |
| FP0802 | `Functional`, Error | Uses an Async type (entry rule below); an `async` lambda or anonymous method | see entry rule; the `async` keyword |
| FP0803 | `Functional`, Error | A type outside core derives from a core class or implements a core interface | the name token of that core type in the base list |
| FP0901 | `Functional`, Error | Switches a rule off in source for core code ("FP0901: switches in source"). (a) A `#pragma warning disable` that names an `FP` rule, or names no rule, when the lines it switches off hold a token of a core type or of a top-level statement of a core program. (b) A `[SuppressMessage]` or `[UnconditionalSuppressMessage]` whose check id, up to an optional `:` and title, is an `FP` rule: on a core type or on a declaration inside one (member, accessor, parameter, local function, lambda), or at assembly or module level where the compiler applies it to core code. (c) A `[GeneratedCode]` attribute (`System.CodeDom.Compiler.GeneratedCodeAttribute`, resolved by symbol) that lands on the declared symbol of a type or delegate carrying `[Fprog.FunctionalCore]` in its own attribute lists, on a member, accessor, positional record property (`[property:]`) or nested type inside one, on a type declaration enclosing one, or on the assembly or module when the compilation declares such a type in source (other than the six package types of `FprogTypes.cs`), where the walk from the core declaration part reaches it through symbols with one declaration each; one on a backing field, primary constructor, parameter, return value, foreign target or stopped by a multi-part type removes nothing and is not reported. (d) A `//` or `/* */` comment in the leading trivia of the file's first token holding `<auto-generated` or `<autogenerated` (case-sensitive) in a file declaring a type with `[Fprog.FunctionalCore]` in its attribute lists (`FprogTypes.cs` is exempt when it declares only its six package types). (e) A generated file name (`.g.cs`, `.g.i.cs`, `.designer.cs`, `.generated.cs`, ignoring case, or starting with `TemporaryGeneratedFile_`) on such a file. It carries the tag `NotConfigurable`, so `#pragma warning disable`, `<NoWarn>`, `.editorconfig` and `.globalconfig` leave its findings in place. `.editorconfig`, `.globalconfig` (including `generated_code = true`) and `<NoWarn>` are the consuming project's switches and are not reported; `generated_code = false` overrides (d) and (e), not (c) | (a) the rule name in the directive, or the `disable` keyword when it names none; (b) no location (`Location.None`), since a finding inside the attributed symbol would be suppressed by the attribute it reports; the message names the attribute's file, line and column; (c) the `[GeneratedCode]` attribute; (d) the header comment trivia; (e) the first token of the file |

IDs FP0402 and FPS001 are retired and stay unused: `closed` gives the compiler the knowledge that the private
constructor and the suppressor used to imitate.

### FP0102: hidden inputs

FP0102 reports four forms. `Random`, `Environment`, `TimeProvider`, `Stopwatch`, `RandomNumberGenerator` and
`Thread` are Shell types and arrive as FP0801.

- A use of a member whose row in the member table carries `hidden(kind)` ("The member table"). The message names the
  kinds and the row's instead. Examples: the clock (`DateTime.Now`, `DateTimeOffset.UtcNow`, `Guid.CreateVersion7()`),
  the local time zone (`TimeZoneInfo.Local`, `DateTime.ToLocalTime`, `new DateTimeOffset(dateTime)` and the implicit
  conversion from `DateTime` to `DateTimeOffset`, `DateTime.IsDaylightSavingTime`, `TimeZoneInfo.ConvertTimeToUtc`),
  the platform (`BitConverter.IsLittleEndian`, `BitConverter.GetBytes`, `TimeZoneInfo.FindSystemTimeZoneById`,
  `CultureInfo.GetCultureInfo`), the current culture as a value (`CultureInfo.CurrentCulture`,
  `RegionInfo.CurrentRegion`, `StringComparer.CurrentCulture`, `StringComparison.CurrentCulture`), per-process hash
  codes (`string.GetHashCode`, `object.GetHashCode`, the members of `HashCode`), randomness (`Guid.NewGuid`) and
  process-wide state (`string.Intern`). The hash codes of `int`, `long`, `char`, `bool`, `double`, enums, `Guid`,
  `DateTime`, `TimeSpan` and `decimal` come from the value with no seed; their rows are `total`.
- A row's hidden-unless condition ("The member table") states when the member reads none of its hidden inputs; a use
  that meets it is not reported. The date rows use three facts about a constant format, or each format of an array
  written in place:
  - `zonefree(p)`: the format names no time zone. Outside quotes and escapes it has no `z` or `K`, and for parsing no
    `Z`, which the parser reads as UTC; a standard format counts when its invariant pattern names no zone: `d`, `D`,
    `f`, `F`, `g`, `G`, `m`, `M`, `s`, `t`, `T`, `y`, `Y`, and for formatting also `r`, `R` and `u`.
  - `zoned(p)`: a custom format with `z`, so every text that parses carries its offset.
  - `dated(p)`: the format names the full year, as at least three `y` or the standard formats `d`, `D`, `f`, `F`,
    `g`, `G`, `s`, `y`, `Y`, so parsing takes no part of the date from the clock and no century from the calendar's
    two-digit year setting.

  `DateTime.ToString(format, provider)` reads no zone with `zonefree(format) && invariant(provider)`:
  `day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)` passes, `day.ToString("o", …)` (`K`) and
  `"HH:mm zzz"` report. `DateTime.TryParseExact` reads neither the clock nor the local zone when the format is
  `dated` and either the styles are `AssumeUniversal | AdjustToUniversal`, which keep the result in UTC, or the format
  is `zonefree` and the styles assume and adjust no zone (`None`, the white-space flags, `NoCurrentDateDefault`,
  `RoundtripKind`). `DateTimeOffset.TryParseExact` does so when the format is `dated` and either `zoned` or parsed with
  `AssumeUniversal`; otherwise a text without an offset takes the local one.
- A use of a constant member that succeeds at analysis time is a constant ("The member table"), so
  `new Uri("https://example.com")` reads neither the platform nor a registered parser, while `new Uri(text)`,
  `new Uri("/etc/hosts")` and `new Uri("myapp://open")` report.
- The current culture of a call that FP0106 reports goes to FP0106 alone, so `int.Parse(text)` gets FP0106 and
  FP0302, and `string.Join(",", numbers)`, which has no overload with a provider, gets FP0102.
- In the body of a `GetHashCode` override, the place for hash codes, a row whose kind is `hash` alone is exempt.
- Static state of a Pure type: a static field that is neither `readonly` nor `const`; a static property that has a
  `set` accessor.
- A call to a method named `GetHashCode` of a type without a row: a core type, a source type, a Shell type or a type
  named in `fprog_pure_apis`. The body of a `GetHashCode` override is exempt.
- A use that lets the order of a hash-ordered collection out ("Hash order", below).

#### Hash order

`ImmutableHashSet<T>`, `ImmutableDictionary<TKey, TValue>`, `FrozenSet<T>` and `FrozenDictionary<TKey, TValue>`, with
their builders and their `Keys`, `Values` and `Items`, enumerate in the order of their keys' hash codes. The hash seed
of `string`, of tuples and of `HashCode` changes from process to process, so for such a key the order is a hidden
input of the kind `hash`, which no argument carries. `ANcpLua.Fprog.Analyzers/Shared/HashOrder.cs` decides it. A
member table row describes one member and cannot hold this: the same `string.Join` or `foreach` is order-free over a
list and reads the seed over an `ImmutableHashSet<string>`.

- **Stable key**: a key whose hash code is the same in every process: the integral types, `bool`, `char`, enums,
  `Guid`, `Nullable<T>` of one, a type parameter constrained to `Enum`, and a record struct declared in source whose
  `GetHashCode` the compiler writes and whose fields all have stable keys. Every other key varies: `string` under any
  comparer, tuples, record classes, every other type. Measured on 2026-12-01 with SDK 11.0.100 on osx-arm64, in seven
  processes each: one order for `long`, `char`, `byte`, `bool`, `nint`, `int?`, `FrozenSet<int>`, `FrozenSet<Guid>`, a
  record struct of two `int` members and one of an enum and an `int`; seven orders for `string` and `(int, int)`; two
  orders for a record class of two `int` members. A record class hashes its `EqualityContract`, a `Type` whose hash
  code is the object's identity, and the order changed when the program had requested other identity hash codes
  first. `FrozenSet<string>` and `FrozenDictionary<string, TValue>` kept one order in three runs on 2026-11-28; their
  documentation promises none, so they count as varying. A type joins the stable keys once a run in separate
  processes shows one order.
- **Order-free use**: a use whose result is the same for every enumeration order:
  - membership, lookup and size: `Contains`, `ContainsKey`, `TryGetValue`, `GetValueOrDefault`, `Count`, `IsEmpty`,
    `Length`, the indexer by key;
  - the collection's own set algebra (`Union`, `Intersect`, `Except`, `SymmetricExcept`, `SetItems`, `RemoveRange`),
    set comparison on any receiver (`SetEquals`, `IsSubsetOf`, `IsSupersetOf`, `IsProperSubsetOf`,
    `IsProperSupersetOf`, `Overlaps`), and a member of a sorted collection, which sorts by its own comparer;
  - conversion to another hash-ordered collection by the immutable and frozen collections (`ToImmutableHashSet`,
    `ToFrozenSet`, `ToImmutableDictionary`, `ToFrozenDictionary`, `CreateRange`, a collection expression), and to a
    sorted collection whose sort reads no culture: a key other than `string`, or a comparer that is neither a null
    constant nor `Comparer<string>.Default` (`ToImmutableSortedSet(StringComparer.Ordinal)`,
    `new SortedSet<string>(set, StringComparer.Ordinal)`, `[with(StringComparer.Ordinal), .. set]`);
  - `Any`, `All`, `Count`, `LongCount`, `Contains`, `Min` and `Max`; `Sum` with an integral or `decimal` result;
    `Order` and `OrderDescending`, and `OrderBy` and `OrderByDescending` with a lambda that returns its parameter or,
    over the pairs of the dictionary itself, whose keys are distinct, the `Key` of its parameter, when they sort
    without the culture in the same sense: `prices.OrderBy(pair => pair.Key, StringComparer.Ordinal)`;
  - the second sequence of `Except`, `Intersect`, `ExceptBy` and `IntersectBy`, which the operator reads as a set;
  - a chain of `Select`, `Where` and `SelectMany` without the index, `OfType`, `Cast`, and `Distinct` without a
    comparer, that ends in an order-free use;
  - passing, returning or storing the collection as its own type: the code that receives it is checked where it uses
    it.
- Every other use inside the core is reported, among them `foreach`, a spread into a list or array, `string.Join`,
  `First`, `ToList`, `ToArray`, `ToHashSet`, `ToImmutableArray`, an explicit `GetEnumerator`, a positional index or a
  list pattern on the `Keys` of a frozen dictionary, `Sum` with a floating-point result, `Order()` of strings, the
  indexed `Select`, and a conversion to a sequence type outside the hash-ordered collections: the collection passed
  as `IEnumerable<T>`, `IReadOnlySet<T>` or `IReadOnlyDictionary<TKey, TValue>`, returned or stored as one.
  `ToHashSet`, `ToDictionary`, `ToList` and `ToArray` keep the order they were filled in, so they let it out.

The message says what to write instead: sort before the order matters, as in `Order(StringComparer.Ordinal)` or,
for a dictionary, `OrderBy(pair => pair.Key, StringComparer.Ordinal)`, or hold an `ImmutableSortedSet` or
`ImmutableSortedDictionary` created with `StringComparer.Ordinal`.

### FP0106: current culture

Culture-free types: `char`, `bool`, `Guid`, `Rune`, `Version`, `Uri`, every enum, and `string` for `ToString`.
A member of these types that reads the current culture anyway has a `hidden(culture)` row in the member table and
goes to FP0102: `char.ToUpper(char)` and `char.ToLower(char)`. `CultureFreeOverloadTests` lists every member of these
types with an overload that adds a `CultureInfo` or `IFormatProvider` and holds each to a row or to a reason why the
provider changes nothing.

| Form | At |
| --- | --- |
| A call to a method of a Pure type, outside the culture-free types, while the type has an overload with the same name and the same parameters plus one `IFormatProvider` or `CultureInfo` (`value.ToString("C")`, `value.ToString()`, `int.TryParse(text, out n)`, `string.Format(format, value)`, `text.ToUpper()`, `Convert.ToDouble(text)`) | the method name |
| `string.Compare`, `CompareTo`, `StartsWith`, `EndsWith`, `IndexOf` and `LastIndexOf` with `string` arguments, bound to an overload that takes neither `StringComparison` nor `CultureInfo` | the method name |
| `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending`, `Order`, `OrderDescending`, `Min`, `Max`, `MinBy`, `MaxBy`, and `Sort`/`BinarySearch` of arrays, lists and spans, with a `string` key or element, when the overload uses the default comparer or the comparer argument is a null constant or `System.Collections.Generic.Comparer<string>.Default`. In a LINQ to Objects query, each `orderby` key bound to a standard ordering method counts | the method name in a call or the key expression in a query |
| `Span<string>.BinarySearch(comparable)` or `ReadOnlySpan<string>.BinarySearch(comparable)` when the comparable is visibly a string, including through a cast to `IComparable<string>`. The search calls the string's culture-sensitive `CompareTo`. A supplied comparable defines its own order. A constant null comparable throws before the search compares any elements | the method name |
| Creating a sorted collection with a `string` key, or giving one a new comparer, when the comparer is missing, a null constant or `Comparer<string>.Default`: `ToImmutableSortedSet`, `ToImmutableSortedDictionary`, `Create`, `CreateRange` and `CreateBuilder` of `ImmutableSortedSet` and `ImmutableSortedDictionary`, `WithComparer` and `WithComparers`, the `Empty` instance of `ImmutableSortedSet<string>` and `ImmutableSortedDictionary<string, TValue>` unless it is the receiver of `WithComparer` or `WithComparers`, the constructors of `SortedSet<T>`, `SortedDictionary<TKey, TValue>` and `SortedList<TKey, TValue>`, and a collection expression of one of these types without such a comparer in `with(…)`. A call that receives a sorted collection or builder keeps its comparer (`ToImmutableSortedSet(builder)`, `Add`, `Union`, `GetViewBetween`) | the method name; the written type name of `new T(…)` or the `new` keyword of a target-typed `new(…)`; the `Empty` name; the collection expression |
| An interpolated string that becomes a `string` and has a hole whose value is `IFormattable` and outside the culture-free types. `string.Create(CultureInfo.InvariantCulture, $"…")` and `FormattableString.Invariant($"…")` are the invariant forms | the expression in the hole |
| String concatenation with such a value as an operand | that operand |

### FP0302: partial members

| Member | At |
| --- | --- |
| A use of a member whose row in the member table is `partial`, unless guarded by its precondition (below), or a use of a constant member that fails at analysis time. A row without a precondition reports at every use (`int.Parse(text)`, `xs.First(predicate)`); one with a precondition reports where the use leaves it open: `new DateTime(year, month, day)`, `names.ToImmutableDictionary(…)` over a parameter, `list.Sort()` over a type without `IComparable`, `value.ToString(format, provider)` with a format from a variable | the method name; the written type name of `new T(…)` or the `new` keyword of a target-typed `new(…)`; the property, field or accessor name; the whole element access of an indexer; the operator token; the conversion expression; the element of a collection initializer whose `Add` it is |
| A read of a dictionary indexer: the type is declared in `System.Collections` or below, implements `IDictionary<,>` or `IReadOnlyDictionary<,>` or derives from `KeyedCollection<,>`, and the indexer takes the key | the whole element access |
| A positional element read, unless guarded: an array, `string`, `Span<T>`, `ReadOnlySpan<T>`, or a `System.Collections*` type through an `int`, `Index` or `Range` indexer | the whole element access |
| `Nullable<T>.Value`, unless guarded: the member table row with the precondition `HasValue` | the `Value` name |
| Integer or `decimal` division and remainder (`/`, `%`, `/=`, `%=`), unless the divisor is a constant other than zero or guarded | the operator token |
| An explicit reference downcast or unboxing cast between named types (casts from `object`, `dynamic` and type parameters are FP0601) | the cast expression |

The dictionary, positional, division and cast forms have their own model, which covers arrays and built-in
operators as well; where the member table has a row for the same indexer, the row agrees, and the form decides.

A use is **guarded** when its subjects are stable and no bad state that agrees with the known facts satisfies the
path condition. `ANcpLua.Fprog.Analyzers/Shared/PartialUseGuards*.cs` decides it.

- **Subject**: what the operation can fail on. Division and remainder: the divisor `d`. A positional read `c[i]`:
  the index `i` and the size `n` of `c`. `x.Value` on a nullable: `x`. A member of the member table: the arguments
  its precondition names and the size `n` of its receiver or first argument. A subject is a local, a parameter, or a
  path of fields and properties from one of them, from `this` or from a static member, seen through parentheses
  and conversions without an operator method. An `as` conversion is a value of its own, since it gives null for a
  value of another type: a test on `value` says nothing about `(value as int?).Value`. An index or divisor may add
  or subtract a constant (`c[i + 1]`, `c[c.Length - 1]`). Any other index is not understood, so the read is
  reported: an index of a multidimensional array, an `Index` or `Range` held in a variable, an element of an
  element (`grid[r][c]`). A `decimal` divisor is understood with a whole constant added or subtracted, and not with
  a fractional one: `d - 0.5m` is zero for `d = 0.5`, which the search over whole numbers cannot see. With a whole
  offset the bad state puts `d` on a whole number, where comparisons with every constant, whole or not, are read
  exactly.
- **Hoisted value**: a local assigned once, by its initializer, and not aliased stands for that initializer when it
  is `c.Length` or `c.Count` plus or minus a constant, wherever the size of `c` is stable from the declaration to
  the use, and when it is a search position plus or minus a constant. After `var length = values.Length;`,
  `for (var i = 0; i < length; i++) sum += values[i];` is guarded; after `var dot = path.LastIndexOf('.');`,
  `dot >= 0 ? path.Substring(dot) : ""` is guarded.
- **Search position**: the result `r` of `IndexOf`, `LastIndexOf`, `IndexOfAny`, `LastIndexOfAny` and the
  `…AnyExcept`, `…AnyInRange` and `…AnyExceptInRange` forms of a `string`, of `MemoryExtensions` over a span, and of
  `Array` over an array whose type shows one dimension with lower bound 0 (`T[]`). It is a variable with the known
  fact `r >= -1`, since a miss gives -1. When the call searches the collection of the use, read through parentheses
  and conversions without an operator method, and the size is stable from the call to the use, `r` also has an upper
  bound:
  - for a search for one element, `r <= n - 1`: a `char` or `Rune` of a string (ordinal by default, or with constant
    `Ordinal` or `OrdinalIgnoreCase`), one of a set of chars, or a span or array element, one of a set of elements or
    one in a range;
  - for an ordinal sequence search (`IndexOf` or `LastIndexOf`) whose needle is a constant, non-empty text of length
    `L` (also when converted or turned into a span by `AsSpan()`), `r == -1 || (r >= 0 && r <= n - L)` (which for
    `L = 1` reduces to `r <= n - 1` since `n >= 0` and `r >= -1`): a string overload with constant `Ordinal` or
    `OrdinalIgnoreCase`, or a `MemoryExtensions` span overload that compares ordinally (the two-parameter overloads or
    the three-parameter overload with constant `Ordinal` or `OrdinalIgnoreCase`). The disjunction keeps the miss open
    when `n < L - 1`, so an unchecked `address.Substring(address.IndexOf("://", StringComparison.Ordinal) + 3)` still
    reports because `""` throws;
  - for any other search, `r <= n`: a culture comparison, a string sequence overload without `StringComparison` (which
    compares by culture), an empty or non-constant needle, or a `SearchValues<string>`, since an empty needle, or one
    the culture ignores, matches at `n` or above `n - L`.
  Measured on 2026-12-01 with SDK 11.0.100 (ICU, macOS) over 20,007 strings of up to 8 characters with ignorable,
  expanding, combining and surrogate characters, under the invariant, de-DE, tr-TR and en-US cultures: no element
  search above `n - 1` in 480,168 to 1,120,392 calls per overload family, none above `n` in up to 16,325,712 calls
  of the others, and none below -1; `"abc".LastIndexOf("", StringComparison.Ordinal)` and
  `"abc".LastIndexOf("\u00AD", StringComparison.InvariantCulture)` give 3, `"".IndexOf('\u00AD',
  StringComparison.InvariantCulture)` gives 0, and `Array.IndexOf` of an array with lower bound -5 answers a miss
  with -6. Measured on 2026-12-03 with SDK 11.0.100 (ICU, macOS) in
  `PartialUseGuardsTests.OrdinalSequenceSearchBoundHoldsOverGeneratedTextAndNeedles` over 2,000 generated texts and
  120 non-empty needles covering both cases, special case-mapping characters, surrogates and the soft hyphen:
  2,400,000 calls across `string` (`Ordinal`, `OrdinalIgnoreCase`), `ReadOnlySpan<char>` and `Span<char>` `IndexOf`
  and `LastIndexOf` produced 112,376 matches, none above `n - L` and none below -1, while
  `"ab".IndexOf("a\u00ADb", …)` gave 0 (`> n - L = -1`) under the invariant, de-DE, en-US and tr-TR cultures. So
  `path.Substring(path.LastIndexOf('/') + 1)` and `at >= 0 ? address.Substring(at + 3) : address` after
  `var at = address.IndexOf("://", StringComparison.Ordinal);` are guarded, while
  `path.Substring(path.LastIndexOf('/'))` and `address.Substring(address.IndexOf("://", StringComparison.Ordinal) + 3)`
  report because a miss gives -1.
- **Bad state**: a value of the subjects for which the operation fails. Division and remainder: `d = 0`. `c[i]`:
  `i < 0` or `i >= n`. `c[^k]`: `k < 1` or `k > n`. `c[a..b]`: `a < 0`, `b > n` or `a > b`, where `^k` stands for
  `n - k`, an omitted start for `0` and an omitted end for `n`. `x.Value`: `x` is null. A member of the member
  table: the values of its arguments and of `n` for which its precondition does not hold. In a bad state of a read
  the collection exists, and the divisor of a lifted division is `0`, not null.
- **Precondition**: each variable of the row's precondition stands for what the use passes: a parameter for its
  argument, `value` for the value a setter receives, `n` for the size of the receiver or of the first argument. A
  comparison whose sides are constants after this has its value, floating-point constants included, so
  `Math.Clamp(ratio, 0.0, 1.0)` and `Enumerable.Range(1, 10)` are guarded. Otherwise each side is a sum over the
  subjects, and a comparison that reduces to a bound on the difference of two of them joins the search:
  `text.Length >= 3 ? text.Substring(0, 3) : text` is guarded, while `text.Substring(start, length)` keeps a sum of
  three variables, which is unknown. An argument that is neither a subject nor a search position (below), such as
  another call's result or a `double` variable, makes its comparisons unknown. A fact that the use proves is true,
  any other unknown; a precondition that its facts and constants decide needs no search, so
  `days.Length > 0 ? days.Min() : …` searches for
  `comparable(DateTime) && (nullable(DateTime) || n > 0)` through `n > 0` alone.
- **Path condition**: everything that must be true for control to reach the use.
  - in the true branch of an `if`, `?:`, `while` or `for` with condition `G`: `G`; in the false branch of an `if`
    or `?:`: not `G`. The code after a loop learns nothing from its condition;
  - in the right operand of `G && …`: `G`; of `G || …`: not `G`;
  - in a switch arm or section with `when G`, and in a `catch` handler with `when (G)`: `G`;
  - in an arm or section of a switch over a value: its pattern and `when` hold, and the pattern and `when` of
    every earlier arm or case label do not. A `default` label comes after every other label, wherever it stands;
  - after an earlier statement `if (G) S` in the same or an enclosing block, when the end of `S` is unreachable:
    not `G`; with an `else` whose end is unreachable: `G`. A local function can be called before the statements
    that precede it in its own block, so they say nothing about its body.
- **Known fact**: true without a test. A constant has its value. `n >= 0`, and so is a subject that reads `Length`
  or `Count` of a System collection, string or span (`Enumerable.Range(0, values.Length)`). A search position lies in
  its range (above). An unsigned index is `>= 0`. A `for` variable of at least 32 bits (`int`, `uint`, `long`,
  `ulong`, `nint`, `nuint`, `decimal`, `Int128`, `UInt128`, `BigInteger`) that starts at a constant `k` and changes
  by `++` or `+=` a positive constant and in no other way is `>= k`. One that starts at `n - k`, with `k >= 0`, and
  changes by `--` or `-=` a positive constant and in no other way is `<= n - k`, while the size is stable from the
  initializer to the use. One that starts at a search position plus a constant is at least that value while it
  grows in this way and at most that value while it shrinks in this way, so
  `for (var i = text.LastIndexOf('/'); i >= 0; i--)` reads `text[i]` guarded. A narrower variable wraps around while
  it counts towards the size of a collection: a `byte` counts 250, …, 255, 0, so it has no such fact.
- **Stable**: the subject has the same value at the test and at the use. FP0302 checks what the member itself
  does between the two. The code the member calls is held to the rules that own its effects ("Boundaries"), so a
  call of a method, constructor, accessor or operator, a delegate call (also one without arguments), and an
  interface or virtual call on a Pure type leave a subject stable.
  - *Between*: an operation runs between the test and the use when it ends after the test and no later than the
    use, outside the test and outside the subjects the use reads, so `(d = 0) / d` writes `d` between them; when
    a loop around the use repeats it without repeating the test (a `for` initializer and a `foreach` collection
    run once); and, for a test in a `catch` filter, when it lies in the `try` block, whose `finally` clauses run
    after the filter and before the handler. A `for` variable's own incrementor runs after the body and is not
    between.
  - Nothing in the member writes the subject between: an assignment, `++`, `--`, a compound assignment, a `ref`
    or `out` argument, and for a field of a struct also `this = …` and `ref this` handed to a call. A call of a
    System struct's method that is not readonly writes its receiver, as `reader.Read()` moves a `Utf8JsonReader`. A
    path of fields and properties is identified by its symbols, and a write to any of them counts.
  - Not stable, because other code can change it through an alias: a `ref`, `out`, `in` or `ref readonly`
    parameter and a `ref` local, for every subject and for the collection, whether its size is fixed or not; a
    subject that a `ref` local, `&`, or a `ref` or `in` argument of a call that returns a reference or a ref struct
    aliases (`ref var r = ref Same(ref d)`, `new Span<int>(ref d)`, `ref var self = ref this`); a subject that a
    lambda or local function writes. A test outside a lambda or local function guards a use inside it when nothing
    writes the subject at all, and not for shared storage, a getter or the size of a resizable collection, since
    the lambda can run later.
  - Storage that other code shares: a field without `readonly`, a property with a `set` accessor, a
    primary-constructor parameter that a member reads. It is stable when the member does not *leave* between
    (below). FP0201 and FP0202 report the code that writes such storage.
  - A *getter*: a property declared outside the System namespaces that computes its value or that an override can
    replace (a virtual, abstract or interface property, an extension property), and a System property of an object
    whose size is not fixed (`list.Count`, `dict.Keys`, `cursor.Current`). It is stable when, in addition, the
    member neither leaves nor makes a *change* (below) between the test and the use, and makes no change in a
    lambda, local function or delegate other than the function that holds the use, since a call can run those at
    any time. An automatic property reads its backing field and is plain storage: in source, a property with a
    backing field and accessors without bodies; from metadata, a getter with the compiler's `[CompilerGenerated]`
    mark next to the backing field the compiler emits (`<Name>k__BackingField`), itself marked, since the mark alone
    can be written by hand. A build imports the public and protected members of a referenced assembly and not that
    private field, so there a property from metadata counts as a getter. A System property of a struct reads the
    struct's own storage, and one of an array, `string`, span, or an immutable or frozen collection other than a
    builder reads a size that is fixed.
  - A static property of a System type, such as `DateTime.Now`, is not stable: each read can return a new value.
  - The size `n` of the indexed collection: the size of an array, `string`, span, and an immutable or frozen
    collection other than a builder is fixed; every other collection is resizable, and its size is stable under
    the conditions of a getter.
- **Change**: a write in the member to storage other than a plain local or by-value parameter (a field, a property,
  an element, an event, `this`, storage behind a `ref` local or parameter), or a mutating call (`Mutators.cs`),
  whether it shrinks or grows a collection. A delegate made from a mutating method group, as in `Run(items.Clear)`,
  is a change wherever the member makes it. A change counts whichever reference it goes through, because a wrapper,
  a view or another object can share the storage behind a size or a getter: `new Collection<int>(list)`,
  `list.AsReadOnly()`, `dict.Keys`, a core object that keeps the list. It does not count when it lands in storage
  that nothing else holds and that the subject does not read:
  - the own storage of a value-type local or parameter, written through its fields (`pair.Left = 5`);
  - the object that an object or collection initializer fills (`new List<int> { 1 }`), when its creation receives
    no collection (as for a fresh local, below);
  - a **fresh local**. Every assignment of the local, its initializer included, creates a new object (`new` of a
    System type, an array creation, a collection expression, a static `CreateBuilder` of a
    `System.Collections.Immutable` type, `ToBuilder()` of an immutable collection, `GetEnumerator()` of a System
    type), and the creation receives no collection: no argument binds to a parameter of type `object`, a type
    parameter, an array, a span or memory, an `ArraySegment<T>`, or a type that implements `IEnumerable` other than
    `string`. Every other use of the local is the collection of a `foreach`, the value its own function returns
    (while no lambda or local function holds the local), or the receiver of a call, property or indexer whose
    result is discarded, a value type, a `string`, a collection of fixed size or the local's element type. So `new List<int>(items)` and
    `new Collection<int>(items)` are not fresh, nor is a list whose `Keys`, `AsReadOnly()` or `Where(…)` the member
    keeps. Freshness sets the local apart from other objects, not from a change made through itself: a change
    through the fresh local at the root of the subject's path, or of the indexed collection, counts
    (`list.Clear()` between `list.Count > 0` and `list[0]`, `cursor.MoveNext()` between a test on
    `cursor.Current` and its use, `builder.Count = 0` before `builder[0]`).
- **Leaving**: an `await`, including those of `await foreach` (before the first element and between elements) and
  of `await using` (where the resource is disposed), a `yield return`, and a function pointer call. Other code runs
  before control comes back, and the caller may hold the collection.

A condition is read in three-valued logic: true, false, unknown. `false && unknown` is false, `true || unknown` is
true, `!unknown` is unknown. The rule understands:

- numeric literals and constants within ±2^40; the subjects; `n` as `Length` or `Count` of the collection, also
  through `?.`; a hoisted value; a search position; `IsEmpty` and `IsDefaultOrEmpty` as `n == 0`; `Any()` of
  `Enumerable` or `ImmutableArrayExtensions` without a predicate as `n > 0`; a list pattern on the collection as its
  length test (`[]` is `n == 0`, `[_, _]` is `n == 2`, `[_, _, ..]` is `n >= 2`). `Length`, `Count`, `IsEmpty` and
  `IsDefaultOrEmpty` stand for the size when the collection's System type declares them; an extension property and
  a property that a derived type declares with `new` are other values;
- `+` and `-` with a constant, read as mathematical integers, as long as the sum of the constants stays within
  ±2^40. On `uint`, `ulong` and `nuint` they wrap below zero and are unknown; on `BigInteger`, `Int128` and
  `UInt128` they are operator methods and unknown;
- `==`, `!=`, `<`, `<=`, `>`, `>=`, also lifted to nullable values and on `BigInteger`, `Int128` and `UInt128`;
  constant, relational, type, `null`, `{ }`, `var`, discard, `and`, `or` and `not` patterns, and a property pattern
  on the collection's `Length`, `Count`, `IsEmpty` or `IsDefaultOrEmpty`; `HasValue`, `== null` and `is null` on
  the nullable;
- the unsigned bounds idiom: a comparison of `(uint)a` with `(uint)b`, where `a` and `b` are `int` values and at
  most one side is a constant of the signed range instead of a cast (likewise `(ulong)` of `long` and `(nuint)` of
  `nint`). `==` and `!=` are `a == b` and `a != b`. `(uint)a < (uint)b` holds when `a` and `b` have the same sign
  and `a < b`, or when `a >= 0 > b`; `<=` the same with `a <= b`; `>` and `>=` swap the sides. With `n >= 0`,
  `(uint)i < (uint)c.Length` is `0 <= i && i < n`;
- `!`, `&&`, `||`.

Everything else is unknown, and an unknown path condition counts as reachable. Every understood comparison is a
bound on the difference of two integers, so the rule searches the bad states exactly: it applies the bounds, then
splits each disjunction that they neither imply nor decide. The rule gives up and reports the use when the member
holds a `goto`, when the path condition holds more than 1024 atoms, and when the search needs more than 4096
splits. An atom is each comparison, each `HasValue`, `IsEmpty`, `IsDefaultOrEmpty`, `Any()` and `is` type test,
each case label, each pattern other than `and`, `or` and `not`, and each other boolean operand, unknown ones
included; `!`, `&&`, `||`, `and`, `or` and `not` join them. A switch section runs when one of its labels
matches and no label of an earlier section does, so a section whose case labels and those of the sections before
it number more than 1024 is reported; a `default` label in it adds every case label of the switch. A condition,
pattern or value nested more than 100 levels deep is unknown.

The message names the way around the failing call first: the row's instead for a member of the member table, and for
the dictionary, position, division and cast forms `TryGetValue`, a list pattern or an index test, a divisor test and
a type pattern. It then names `Fprog.Option<T>` and `Fprog.Result<T, TError>` for the failure and `FPROG_TYPES` as
their source ("Package and release"), in place of a stand-in value such as `0`, `""` or an empty collection, and
says to fail the whole result, not each element, when a batch fails on a bad element. For an integer conversion that
can overflow, check the range and cast the value on the in-range branch.

### Reached from a parameter, reached from a field, mutating call (FP0104, FP0105, FP0203)

- A write lands in **memory the caller owns** when the path from the parameter to the written location crosses
  shared storage. The path can start at a reference, span or memory parameter, or at a parameter passed by
  `ref` or `out`. It can also cross a reference, span or memory read from a field, property or element, or
  follow a writable `ref` field or result. Examples are `orders[0].Lines.Add(x)` for `ImmutableArray<Order>`
  and `pair.First.Total = 0` for a tuple or record struct. Replacing `pair.First` or rebinding a `ref` field
  of a by-value parameter changes that parameter's own storage. FP0103 covers direct writes to the named
  `ref` or `out` parameter at its signature.
- An expression is **reached from** a parameter when it is the parameter; a field, property, indexer or element
  read from something reached; `?:`, `??` or a switch expression with a reached branch; a span or memory made from
  something reached by `AsSpan`, `AsMemory`, slicing or an implicit conversion; a wrapper created over something
  reached that shares its storage (`new Collection<T>(list)`, a read-only view of `System.Collections.ObjectModel`
  over its collection, and an `ArraySegment<T>`, span or memory constructed over an array); something reached after
  a conversion that keeps the reference; or a local that stands for something reached. A local stands for it when
  each of its assignments is such an expression: declared locals, `ref` locals, `foreach` variables, pattern
  variables at any depth, deconstruction variables. Each element of a tuple local is followed on its own, by
  its declared name or its `ItemN` position. Assigning the whole tuple supplies every element. Assigning
  `pair.Items` or its positional alias `pair.Item1` supplies only the first element when `Items` is first.
  A write through a `ref` local bound to that element also supplies its value. For a nested element,
  assignments to its enclosing tuple count as well.
  This also applies around a cycle of assignments. In `pair = (new Cell(), copy.Item1)` the second element
  continues with the first element of `copy`.
- A conversion **keeps the reference** when it is an identity or reference conversion, wraps a struct in
  `Nullable<T>` or unwraps it, or converts a tuple whose selected element is converted that way: in
  `(IList<int> Values, int Kind) chosen = useFixed ? (fixedScores, 0) : (openScores, 1);`, `chosen.Values` is
  the caller's array or list. A boxing, numeric or user-defined conversion hands over a value of its own.
- A call hands on what it received in three cases.
  - A **view** of its receiver: `Slice` of a span, memory or `ArraySegment<T>`, `AsSpan` and `AsMemory`,
    `SortedSet<T>.GetViewBetween`, `GetAlternateLookup` and the `out` result of `TryGetAlternateLookup`, and
    `AsReadOnly`. The result is the receiver's storage: `set.GetViewBetween(0, 10).Clear()` clears `set`.
  - An **element** of its receiver: a call on a reached collection whose result or `out` variable has the
    collection's element type, a reference type or a struct that carries one (`orders.First()`, `orders.Find(…)`,
    `byId.TryGetValue(id, out var order)`), and `LinkedList<T>.Find` and `FindLast`, which hand out a node of the
    list. That element is reached.
  - A **source call**: a method declared in source, a member of a core type from a referenced assembly, or a
    delegate call. It can return what it receives or something held inside it, so its result is reached when its
    receiver or an argument is reached and has a type that can carry a reference (not a `string` and not an
    unmanaged value): `Same(list).Clear()` for `static List<int> Same(List<int> l) => l`. The rule does not look
    into the callee, so a write to a copy that such a call returns is reported as well. A delegate's own target and
    the variables it captured are left to the author.
- A **new object** is fresh: `new`, `with`, an array, a collection expression, an anonymous object, a boxed copy,
  and the result of every other framework call (`values.ToArray()`, `source.ToList()`, `frozen.ToBuilder()`). A
  write to the new object itself, as in `new List<int>(source).Add(1)`, writes nothing the caller owns. What is
  read out of it is what its creation received: constructor arguments, initializer values, elements, the elements
  of a spread, the operand of `with`, and the receiver and arguments of a framework call. So `new[] { list }[0]`,
  `KeyValuePair.Create(1, list).Value`, `new Holder(list).Items` and `lists.ToList()[0]` are reached from `list` or
  `lists`. A member that an object initializer or `with` assigns holds the assigned value, and `with` copies every
  other member from its operand: `(pair with { Items = [] }).Items` is fresh, `(pair with { Tag = 2 }).Items` is
  `pair.Items`. An array or System collection whose elements are unmanaged values, and a `string`, hold no
  reference. A local copy of a struct has its own slots, and a reference or view it carries can still reach the
  source. A writable `ref` result used as a target designates storage reached from its receiver. Tuple
  deconstruction follows the source of each selected element.
- **Reached from a field** uses the same steps with an instance field of `this`, a static field or a source
  property of either kind with a backing field. Outside its construction the object itself counts as well: a
  computed property or instance method called on `this` can hand out what the object holds (`Items.Clear()` with
  `Items => _items`), a mutating call on the object itself and a write to a slot that a System base type declares
  change state it inherited (`Clear()` or `this[0] = 0` in a class deriving from `List<T>`, `ClearItems()` in one
  deriving from `Collection<T>`), and the `field` keyword writes the backing field of its property, which outside
  the property's own `set` accessor (FP0202) and `init` accessor changes state after construction
  (`get => field ??= []`). A static member that needs no state of the object hands none out (`Make().Add(1)` for
  `static List<int> Make() => []`). Direct writes to a field's own storage are covered by the field-declaration and
  static-state rules.
- **Construction**: the instance constructors and the field and property initializers of the type that declares a
  field, and for a static field its static constructor and static initializers, cover the code that runs while
  they run. A lambda or anonymous method can run later, as the one a `Lazy<T>` keeps, so a write in it changes
  state after construction; so does a write in a local function that is used as a delegate or called from such
  code. A local function that the constructor calls directly, and uses in no other way, runs during construction.
  During construction an own field or automatic property holds what the construction stored there: the values
  that constructor assigns to it, its initializer, the `out` result of an element call
  (`byId.TryGetValue(1, out _items)`), and in a struct the value assigned to all of `this` (`this = other`, a
  deconstruction into `this`, `out this`), which fills every field from that value. A computed property or
  instance method called on `this` reaches what the construction stored in the own fields. A write through them
  reaches what those values reach. Storage the construction created is its own and reported by neither rule. A
  parameter's storage is the caller's, so `_items = items; _items.Clear();` and `this = other; Items.Clear();` are
  FP0104. Storage read from another field or a static member was there before, so a static constructor that clears
  `Alias = Store.Items` is FP0105. A field that a base type declares, and the storage a class inherits from a
  System base type, were filled by the base constructor, so a derived constructor that writes through them changes
  state after construction (FP0105); hand the values to the base constructor instead. A value that the
  construction stores elsewhere counts as created by it: one that a chained constructor (`: this(…)`) assigns, and
  an initializer in another file of a partial type.
- A **mutating call** writes its receiver: an instance method, or an extension method of
  `System.Collections.Generic.CollectionExtensions`, bound to `System.Array`, `StringBuilder`, `Span<T>`, or a
  `System.Collections*` type outside `.Immutable` and `.Frozen` (their nested `Builder` types count), whose name is
  in the shared table of mutating members in `ANcpLua.Fprog.Analyzers/Shared/Mutators.cs`. `MoveNext` and `Reset`
  of a System enumerator, a type that implements `IEnumerator` or a nested `Enumerator` type, write the
  enumerator. The static writers of `System.Array`, `System.Buffer` and `System.MemoryExtensions` (`Sort`,
  `Reverse`, `Clear`, `Fill`, `Copy`, `BlockCopy`, …), `CollectionsMarshal.SetCount`, and every `CopyTo` or
  `TryCopyTo` write their destination argument.
- The record member `PrintMembers(StringBuilder)` appends to its parameter by contract and is exempt from FP0104.

### Handling a case (FP0502)

A label handles a case when it has no `when` clause and its pattern accepts every value of the case. This includes
a type or declaration pattern that names the case or one of its base types or interfaces, a recursive pattern of
such a type whose subpatterns are all `_` or `var`, an `or` pattern with such a side, and an `and` pattern whose
sides both do. A closed case with a complete case list is handled when each of its own cases is handled. FP0502
speaks when the statement has no catch-all for the switched value. A statement with one gets FP0501 there. A
catch-all on a property or position of a case, as in `case Holder { Child: var child }:`, gets FP0501 too and
leaves the other cases to FP0502.

### Entry rule (FP0801, FP0802)

A Shell value (for FP0802: an Async value) is reported once, where it enters core code.

1. A written name of a Shell type (for FP0802: of an Async type): the rightmost name token (`File` in `System.IO.File.ReadAllText`, `Task` in
   `Task<int>`). Every position counts: member signatures and bodies, base lists, type arguments, `typeof`, casts,
   `new T(…)`, static member access.
2. A use without a written type name, on an expression that is **unanchored**:
   - a member of such a type (call, property, field, event, method group, extension method, `using static`
     member): the member name;
   - a target-typed `new(…)` that creates such a type: the `new` keyword;
   - an indexer of such a type: the whole element access;
   - an operator or user-defined conversion of such a type: the operator token, the opening parenthesis of an
     explicit cast, or the operand for an implicit conversion;
   - an expression of such a type used as the operand of `foreach`, `using` or `await`, as an argument, as the
     target of a delegate call, or as a returned value: that expression;
   - an extension method of such a type that a `foreach`, an `await`, a deconstruction, a positional pattern or
     a clause of a query expression binds without naming it (`GetEnumerator`, `GetAwaiter`, `Deconstruct`,
     `Select`, `Where`): the operand, the deconstructed value, the positional pattern, or the keyword of the
     first such clause of the query.

An expression is **anchored** when it, or a receiver inside it, is already reported by this rule, or when it
reads a parameter, local, field or property whose type syntax carries a reported name. A local is also anchored
when each assignment comes from an anchored expression, including copies, `foreach` elements and pattern bindings.
Each result alternative of a conditional, coalescing or switch expression assigned to a local needs an anchor.
A `using` declaration anchors its resource at the initializer. For
`var r = new StreamReader(path); var copy = r; copy.ReadLine();`, the only report is at `StreamReader`.
The target type of a target-typed `new` also anchors it when that type is written and reported in core.
A collection expression hands its target type on to its elements and is anchored by that type or by an element.
For an array the message names the element type.
An anchored expression adds nothing.
Attribute lists, `using` directives, `nameof` operands and documentation comments lie outside the rule.

FP0601 reports `dynamic`, so a call bound at run time is already marked at its source.

### FP0901: switches in source

The message says to change the code as the finding says, and that a rule is switched off in the consuming project's
`.editorconfig`, where its maintainers see it (the message's words: "where the owner sees it"). FP0901 follows the
compiler's own reading of a switch, measured with Roslyn 5.12.0 on 2026-12-01: `CompilerSwitchTests.cs` pins the
compiler's reading, `Fp0901Tests.cs` the rule's.

- A `#pragma warning disable` switches a rule off up to the next `#pragma warning restore` that names it or names no
  rule, or to the end of the file; `#pragma warning enable` ends nothing. A bare `disable` lasts up to a bare
  `restore`. The compiler matches rule names case-sensitively, so `fp0302` switches nothing off and is not reported.
  A directive in an inactive `#if` branch is skipped text, which FP0901 skips as well. Comments and directives are
  no code, so a region without another token is not reported.
- A check id counts up to an optional `:` and title (`"FP0302:Use total operations in the functional core"`), also
  when it comes from a constant, an alias of the attribute or a named argument, and is matched case-sensitively.
  FP0901 reports an attribute inside a core type wherever it stands, also on a lambda, where the compiler applies
  none.
- At assembly or module level the compiler applies a suppression without a target to the whole compilation when its
  scope is empty or `module`; FP0901 reports it when the compilation declares a core type. The compiler reads a
  target under the scope `member`, `type`, `namespace` or `namespaceanddescendants`, case-insensitive, and a `~`
  documentation id there names its symbol whatever the scope says (`Scope = "member", Target = "~T:Orders"` covers
  the type). A suppression of a type covers the types nested in it. FP0901 resolves a `~` documentation id and
  reports a member of a core type, or a type or namespace that holds a core type; a target in the legacy format
  (`Namespace.Type.#Member`), which the compiler also resolves, counts when the compilation declares a core type. A
  target without a scope or under another scope (`module` included), a scope without a target and a target that
  names nothing suppress nothing and are not reported.
- Tagged `NotConfigurable`, a finding stays under `#pragma warning disable FP0901`, also on that directive's own
  line, under `<NoWarn>`, under `severity = none` for the rule or for the category `Functional` in `.editorconfig`
  or `.globalconfig`, and, when it has no location, under a `[SuppressMessage]` with the id FP0901 on a type. Such
  an attribute removes the pragma findings inside its type, and FP0901 reports the attribute without a location. A
  suppression of FP0901 for the whole compilation removes every finding ("Boundaries").
- Generated code, measured with Roslyn 5.12.0 on 2026-12-04 (`CompilerSwitchTests.cs`, with FP0302 and two probe
  analyzers that the tests compile, `Tests/Shared/ProbeAnalyzers.cs`). A rule that passes
  `GeneratedCodeAnalysisFlags.None` loses its findings under each of these marks:
  - `System.CodeDom.Compiler.GeneratedCodeAttribute`, resolved by symbol (also through a `using` alias), on the type
    (a union included), on a method, constructor, property, accessor, field or event, without a target or with the
    declaration's own (`[property:]`, `[event:]`), on the property of a positional record parameter (`[property:]`), on
    a nested type, on an enclosing type, or on the assembly or the module, which covers every file. One on a parameter,
    a return value, a backing field (`[field:]` on a property, a field-like event or a positional parameter), a primary
    constructor (`[method:]` on a type), a local function or a lambda removes nothing, nor does one under a target the
    declaration does not have (`[method:]` on a property, `[type:]` on a method: CS0657, ignored), an attribute of that
    name in another namespace or one on a sibling member. A symbol with more than one declaration counts as not
    generated, and the walk to the enclosing symbols stops there: `[GeneratedCode]` on a part of a type with two parts,
    or on such a type around the core type, removes nothing, and one on the assembly or the module does not reach the
    members of such a type, while one on a member with one declaration inside it does. Each part of a partial method is
    a symbol of its own with one declaration and carries the attributes of both, so a mark on either part removes the
    findings in the implementation;
  - a comment in the leading trivia of the file's first token, `//` or `/* */`, that contains `<auto-generated` or
    `<autogenerated` (matched case-sensitively), also after a directive or another comment. A `///` comment, a
    comment after the first token, `<Auto-Generated>` and `auto-generated` without `<` remove nothing;
  - a file name that ends in `.g.cs`, `.g.i.cs`, `.designer.cs` or `.generated.cs`, in any case, or starts with
    `TemporaryGeneratedFile_`; `.gen.cs`, `Generated.cs` and `.g.cs.cs` remove nothing;
  - `generated_code = true` for the file in `.editorconfig` or in a section of `.globalconfig`. `generated_code =
    false` overrides a header and a file name, not `[GeneratedCode]`.

  An analyzer that passes `Analyze | ReportDiagnostics` keeps an error, also one tagged `NotConfigurable`, at a
  `[GeneratedCode]` attribute, at an `<auto-generated>` comment and at the first token of a file that a header, a
  name or `generated_code = true` marks. `IsGeneratedCode` of `SyntaxNodeAnalysisContext` is true for a declaration
  under `[GeneratedCode]`, its own or an enclosing type's, for the attributes on such a declaration (the
  `[GeneratedCode]` itself and a `[SuppressMessage]` included), and for every node of a marked file; it is false for
  an assembly attribute in an unmarked file. That of
  `SemanticModelAnalysisContext` and `SyntaxTreeAnalysisContext` is true for a marked file only, not for a file
  that holds a `[GeneratedCode]` type. `Compilation.Options.SyntaxTreeOptionsProvider.IsGenerated(tree, …)` gives
  `MarkedGenerated` or `NotGenerated` when `generated_code` is set for the file and `Unknown` otherwise; the tree's
  `AnalyzerConfigOptions` hold the value under the key `generated_code`.

  Real generators, measured on 2026-12-04 in a scratch project with SDK 11.0.100: the regex generator writes
  `RegexGenerator.g.cs` with `// <auto-generated/>`, a bare `#pragma warning disable` and `[GeneratedCode]` on its
  members of the user's partial class; the JSON generator writes `<Context>.g.cs` and one file per type with
  `// <auto-generated/>`, `#pragma warning disable CS0612, CS0618` and `[GeneratedCode]` on its partial part of the
  context. Neither writes `[Fprog.FunctionalCore]`. Under `[assembly: Fprog.FunctionalCore]`, and with the attribute
  on the hand-written parts instead, the build reported three FP findings, all FP0801 in the hand-written file.
- Generated-code marks reported by FP0901 (`GeneratedCodeAnalysisFlags.Analyze | ReportDiagnostics`). Because FP0901
  is `NotConfigurable`, these checks require `[Fprog.FunctionalCore]` in the same declaration part in source (resolved
  per part, without merging partial declarations):
  - `[GeneratedCode]` (by symbol) when its `AttributeData` lands on a declared symbol (matched by
    `ApplicationSyntaxReference`) and the walk from the core declaration part reaches it through symbols with one
    declaration each (`DeclaringSyntaxReferences.Length == 1`): a single-declaration type or delegate carrying
    `[Fprog.FunctionalCore]` in its own attribute lists (class, struct, record, interface, enum, delegate, union), a
    single-declaration member (method — including either part of a partial method — constructor, destructor, operator,
    conversion, property, indexer, accessor, field, event, enum member), the positional property of a record parameter
    (`[property:]`) or a single-declaration nested type inside such a declaration at any depth (the core type may have
    several parts), or an enclosing type declaration when the core type, every type between them and the enclosing type
    have one declaration each; and `[assembly: GeneratedCode]` or `[module: GeneratedCode]` when the compilation
    declares in source a type carrying `[Fprog.FunctionalCore]` in its own attribute lists (other than the six package
    types of `FprogTypes.cs`) that has one declaration and so has every type containing it. All are reported at the
    attribute. Attributes on a backing field (`[field:]` on a property, field-like event or positional record
    parameter), a primary constructor (`[method:]` on a class or record), a parameter (`[param:]` included), a return
    value, a local function, a lambda, a foreign target (CS0657) or a symbol stopped by a multi-part type remove nothing
    and are not reported;
  - each `//` or `/* */` comment in the leading trivia of the file's first token holding `<auto-generated` or
    `<autogenerated` (ordinal, case-sensitive) in a file declaring a type carrying `[Fprog.FunctionalCore]` in its
    attribute lists at any nesting, reported at the comment trivia;
  - a generated file name (`.g.cs`, `.g.i.cs`, `.designer.cs`, `.generated.cs`, ignoring case, or starting with
    `TemporaryGeneratedFile_`) on such a file, reported at the first token.
  Not reported:
  - files where `SyntaxTreeOptionsProvider.IsGenerated` returns `MarkedGenerated` (`generated_code = true` in
    `.editorconfig` or `.globalconfig`, the consuming project's switch) skip all three checks, including
    `[assembly: GeneratedCode]`
    and `[module: GeneratedCode]` in that file; under `NotGenerated` (`generated_code = false`), the header and file
    name remove nothing and are not reported, while `[GeneratedCode]` still removes findings and is reported;
  - the package's `FprogTypes.cs` is exempt from the header check only when the file is named `FprogTypes.cs` and
    every type it declares is one of its six types (`Fprog.Some<T>`, `Fprog.None`, `Fprog.Option<T>`, `Fprog.Ok<T>`,
    `Fprog.Error<TError>`, `Fprog.Result<T, TError>`); those six types also do not trigger `[assembly: GeneratedCode]`
    or `[module: GeneratedCode]`;
  - marks over code without `[Fprog.FunctionalCore]` in the marked declaration part (the generated part of a partial
    type whose attribute stands in the hand-written part, and everything under `[assembly: Fprog.FunctionalCore]`
    alone, including `[assembly: GeneratedCode]` and `[module: GeneratedCode]`);
  - the existing `#pragma` and `[SuppressMessage]` checks return early on `context.IsGeneratedCode`, so they report
    nothing in marked files (including a bare `#pragma warning disable` in generator output) and no `[SuppressMessage]`
    inside a `[GeneratedCode]` declaration. Because `SemanticModelAnalysisContext.IsGeneratedCode` does not see
    `[GeneratedCode]` in an unmarked file, a `#pragma` in the leading trivia of a `[GeneratedCode]` member of a core
    type is now reported alongside the `[GeneratedCode]` finding (where `GeneratedCodeAnalysisFlags.None` previously
    dropped it), and a `#pragma` inside a `[GeneratedCode]` partial part in an unmarked file stays reported.

## Conventions

- One analyzer per rule: `ANcpLua.Fprog.Analyzers/Rules/Fp####<Name>Analyzer.cs`. Shared models live in
  `ANcpLua.Fprog.Analyzers/Shared/`: `CoreScope`, `Purity`, `EntryRule`, `UnionModel`, `Mutators`, `LocalAliases`,
  `MutationRoots`, `PartialUseGuards`, `HashOrder` (hash-ordered collections, stable keys and order-free uses),
  `SortedCollections` (the sorted collections and the comparer a sort uses), `MemberTable` (the rows of
  `MemberTable.tsv` and their preconditions),
  `MemberFacts`, `FormatFacts` and `DistinctKeys` (the facts of a precondition), `ConstantMembers` (the members run at
  analysis time),
  `MemberUses` (the rows an operation uses, where to report and the arguments) and `SystemTypes` (numeric kinds,
  LINQ operator classes and the System namespaces). `PartialUseGuards` is one partial class in a file per concern:
  `PartialUseGuards.cs` (subjects, bad states, known facts), `.PathCondition.cs`, `.Conditions.cs` (reading
  conditions), `.Stability.cs`, `.Body.cs` (the index of writes and changes in a member body), `.Preconditions.cs`
  (a member table precondition over the arguments of a use), `.Positions.cs` (the range of a search position) and
  `.Search.cs` (formulas and the search for a bad state).
- Descriptors come from `FpDescriptors`, enabled by default, with the category and severity of where the rule applies
  ("Scope"): `FpDescriptors.Functional` gives category `Functional` and severity `Error`, `FpDescriptors.Unions`
  category `Unions` and severity `Warning`. `FpDescriptorsTests` pins the category and severity of every rule. FP0901
  passes `WellKnownDiagnosticTags.NotConfigurable`, so the switches it reports leave its own findings in place.
  The title says what to write, in a few words ("Return failures as values in the functional core"), and the message
  tells the reader what to write instead and why.
- `AnalyzerReleases.Shipped.md` and `AnalyzerReleases.Unshipped.md` in `ANcpLua.Fprog.Analyzers/` together list exactly the
  IDs of the catalog. A rule's latest row holds its category, default severity and title (in the notes); a change of
  one of them to a shipped rule goes into `### Changed Rules` of `AnalyzerReleases.Unshipped.md`. Release tracking
  reads the id at the call and leaves the other columns to the author (as of 2026-12-01 a wrong category or severity
  there builds), so `demo/count.py` compares them with the SARIF log of the demo.
- Analyzers run concurrently and skip generated code (`EnableConcurrentExecution`, `ConfigureGeneratedCodeAnalysis`),
  except FP0901, which reads generated code (`Analyze | ReportDiagnostics`) to report generated-code marks over
  declarations carrying `[Fprog.FunctionalCore]`.
  A rule that needs the whole compilation builds its model once in `RegisterCompilationStartAction`.
- Tests: `ANcpLua.Fprog.Analyzers.Tests/Rules/Fp####Tests.cs`, one class per rule, methods named
  `FP####_<What>_Reports` or `FP####_<What>_NoReport`, run through
  `FpAnalyzerTestHost.VerifyRuleAsync("FP####", source, cancellationToken)` with markup `{|FP####:span|}`. Each
  form in a catalog row has a `_Reports` test, and each exemption and each neighbouring correct form has a
  `_NoReport` test. Test sources are C# 15 and parse with `LanguageVersion.CSharp15`; a test asks for `Preview`
  only to reach the memory-safety preview. The host switches the other rules off through the compilation options,
  which leave a rule tagged `NotConfigurable` in place, so it runs such a rule in its own tests and in
  `VerifyAllAsync`, and there skips the testing library's pass that adds `#pragma warning disable <rule>` and expects
  every finding to go away. Unions are `union` declarations and `closed` records. Every rule that
  reads a union or a core type has a test where that type comes from a referenced assembly.
- Demo: every case is a pair `demo/UnhappyPath/<Rule>_<Case>.cs` (each reported line ends in `// expect: <ID>`; a
  finding without a source location names its file and line in the message, and that line ends in
  `// expect without location: <ID>`) and
  `demo/HappyPath/<Rule>_<Case>.cs` (the same job done correctly, silent under every rule). An UnhappyPath file
  holds only the bugs its findings report, so its twin fixes those and keeps the file's public members and every
  other value; `make eval` compares an agent's fix with the twin ([docs/EVAL.md](docs/EVAL.md)).
  `demo/KnownGaps/` holds real bugs that still pass, each with its reason in `demo/FINDINGS.md`.
- Spawn as many subagents as useful.

## Package and release

- The product is the NuGet package `ANcpLua.Fprog.Analyzers`, packed from `ANcpLua.Fprog.Analyzers/ANcpLua.Fprog.Analyzers.csproj`. It
  holds the analyzer DLL under `analyzers/dotnet/cs`, the source files `FprogAttributes.cs` and `FprogTypes.cs` under
  `contentFiles/cs/any/Fprog/`, `README.md` and `LICENSE`. It has no `lib/` folder and no dependencies, because the
  compiler provides Roslyn.
- `ANcpLua.Fprog.Analyzers/contentFiles/FprogAttributes.cs` compiles `Fprog.FunctionalCoreAttribute` into the consuming project
  as an internal type; `FPROG_NO_ATTRIBUTES` leaves it out. It declares the same targets as
  `FpAnalyzerTestHost.AnnotationsSource` and `demo/Fprog.Annotations.cs`. Change the three together.
- `ANcpLua.Fprog.Analyzers/contentFiles/FprogTypes.cs` compiles into a project that defines `FPROG_TYPES`:
  `Fprog.Option<T>` with the cases `Some<T>(T Value)` and `None`, and `Fprog.Result<T, TError>` with the cases
  `Ok<T>(T Value)` and `Error<TError>(TError Reason)`, each case a `readonly record struct` and every type `public`
  and `[Fprog.FunctionalCore]`. The types cross assembly boundaries: the project that owns the domain defines the
  symbol, and the projects that reference it use its types. A copy in each project would give every assembly its own
  `Fprog.Option<T>`, and a second definer gets CS0436 (SDK 11.0.100, 2026-12-01). The cases wrap their values,
  because with a bare `T` as a case `Option<object>` and `Result<string, string>` could not tell their cases apart.
  The file carries an `auto-generated` header, so a consumer's analyzers leave it alone, and FP0901 exempts it from
  the header check only when the file is named `FprogTypes.cs` and declares only these six types; `PackageSourceTests`
  hold its declarations and their uses to every rule and the compiler's warnings, in one project and across a
  reference assembly. The surface stays at these six types; a member such as `Map` joins them when a demo needs it,
  held to the same tests.
- `ANcpLua.Fprog.Analyzers.Playground/` is the production NuGet acceptance gate. Run `make playground` to pack and test
  a local candidate. The Playground consumes the package reference and its source files in isolated clean projects. Its
  `ReferencedTypes` project is the domain project of a two-project consumer: it defines `FPROG_TYPES` and returns
  `Fprog.Option<T>` from a public core method (`demo/ReferencedTypes/Guests.cs`), and the consumer project, which
  references it and the package without the define, matches on the result (`demo/HappyPath/Fp0405_FlagTuple.cs`).
  `verify.py` checks that the domain project defines the symbol and the consumer does not. The UnhappyPath build carries
  the consuming project's three switches for FP0901: `<NoWarn>` in the project file, `UnhappyPath.editorconfig` with
  `dotnet_diagnostic.FP0901.severity = none`, which `verify.py` stages next to the sources, and the
  `#pragma warning disable FP0901` in `demo/UnhappyPath/Fp0901_SilencedByPragma.cs`. `verify.py` checks that MSBuild
  passes the first two to the compiler and that every FP0901 finding stays, the one on that directive and the one
  without a location among them. Require a clean happy path and the expected diagnostic ID, source location (for a finding without one, the file
  and line its message names) and count on the unhappy path for every shipped rule. Preserve this coverage when adding
  or changing a rule. The demo and rule unit tests also run in CI.
- Two more Playground consumers in `ANcpLua.Fprog.Analyzers.Playground/Consumers/` pin the default severities. Each is
  a class library as `dotnet new classlib` writes it, plus the package, and `verify.py` stages it outside the
  Playground folder, so that the `TreatWarningsAsErrors` of its `Directory.Build.props` does not reach it.
  `MarkedCore` marks a type that divides by a parameter, and `dotnet build` fails (exit 1) with FP0302 as an error.
  `UnmarkedUnions` holds a `closed` record, no attribute and a `switch` statement that misses a case, and builds
  (exit 0) with FP0502 as a warning. `verify.py` checks that MSBuild passes the candidate's analyzer and no
  `.editorconfig` or `.globalconfig` to the compiler and sets no `TreatWarningsAsErrors`, and compares each finding,
  its level and the exit code of each build.
- For a release, prepare the exact stable `VersionPrefix`, released changelog heading, README version and rule tracking.
  Commit that work to local `main` with the trailer `NuGet-Release: <version>`, then run `make release` from a clean checkout.
  It tests that commit's packed analyzer and pushes the checked SHA to `origin/main` on success. The `check.yml` workflow
  gates the exact stable candidate, reserves its immutable tag, uses NuGet Trusted Publishing and records the GitHub release.
  Watch the successful `publish` job for submission. The read-only `Verify published package` workflow separately retries
  indexing and then runs the release's Playground from nuget.org. Follow [the release and recovery runbook](docs/PUBLISHING.md)
  on a failure. Ordinary commits, including the next development version bump, carry no release trailer.
- `VersionPrefix` in the project file is the next version. A new or wider rule can break a build that treats
  warnings as errors, and a higher default severity can break any build, so such a change is a minor version below
  1.0 and a major version from 1.0 on.
- A new ID goes into `AnalyzerReleases.Unshipped.md`. At a release its rows move to a `## Release <version>`
  section in `AnalyzerReleases.Shipped.md`.
- `make verify-dll` runs RefTrace, the local tool `ref`. `dotnet-tools.json` pins its version, and `make tools`
  restores it from nuget.org, the only package source in `nuget.config`.

## Boundaries

What the rules leave to the author, stated so nobody mistakes it for coverage:

- Delegates, interface calls and type parameters hide their target: `Func<…>` values, `IEnumerable<T>`
  implementations and generic arguments are trusted. FP0104 and FP0105 take a delegate call's result as reached
  when an argument is, and leave the delegate's captured variables to the author.
- FP0104 and FP0105 judge a call by what it receives, not by what its body does. A source method, a constructor
  or a computed member of the object that receives reached storage and returns a fresh object is reported when
  the fresh object is written (`Copy(list).Add(1)`, `new Snapshot(list).Items.Add(2)`, `Computed.Add(1)` for
  `Computed => new()`). Write to a local that the member itself fills, or make a member that needs no state
  `static`.
- FP0105 does not follow a static member that hands out static state: `Shared().Clear()` for
  `static List<int> Shared() => Items;` over a `static readonly` list passes FP0105, and so does a static computed
  property over it. FP0203 reports the mutable list where it is declared
  (`demo/UnhappyPath/Fp0203_StaticMemberHandsOutStaticState.cs`); an immutable collection in its place leaves nothing
  to change.
- FP0302 checks what the member itself does between the test and the use: writes, `ref` aliases, `this = …`, mutating
  calls (`Mutators.cs`) and mutating method groups, `await`, `yield return`, and lambdas or local functions of the
  member that write or mutate. It relies on the other rules for the code the member calls: FP0102, FP0104, FP0105,
  FP0201, FP0202 and FP0203 for core code, FP0801 and FP0802 where Shell or Async code enters, FP0803 for outside types
  that extend core types. A guard holds as long as those rules stay silent: a finding of one of them that the build lets
  pass, because the rule is lowered below `Error` or the finding is suppressed, can leave a guarded use that fails, so
  lowering one of them is a decision about FP0302 too (README, "Configure"). FP0901 reports such a suppression in source
  for core code; a severity in `.editorconfig` is the consuming project's decision and opens the same gap. Delegates,
  interface and virtual calls on Pure types (`IComparer<T>`, `IEnumerable<T>`, `object.Equals`), type parameters, the
  entries of `fprog_pure_apis` and other threads are trusted not to change a subject between the test and the use.
- FP0404 looks at expressions that name a union struct or receive it as their target type. Array elements and
  unassigned fields also hold the empty value when the union's `Value` is an auto-property. A hand-written union
  struct with a computed `Value` defines its own default. For a union read from emitted metadata the rule knows
  the auto-property by the `[CompilerGenerated]` mark on its getter and takes that mark at its word. The compiler
  leaves it off a partial property, so there a partial `Value` with an automatic getter is left to the author.
- FP0304 looks at the expressions in the core that create the default `ImmutableArray<T>`. Array elements
  (`new ImmutableArray<int>[3]`), unassigned fields, the `default` of a struct that holds one, the result of
  `As<TOther>()` when an element is no `TOther` (its row is `total`, since it does not throw), and values from the
  shell still hold the default; test such a value with `IsDefault` or `IsDefaultOrEmpty`.
- For a closed type with an incomplete case list, the compiler requires a catch-all in a switch expression.
  FP0501, FP0502 and FP0503 leave values of that type to the compiler. FP0601 applies the ordinary type-parameter
  checks to a type parameter constrained to it.
- FP0104 and FP0105 do not follow conditions. A local that can hold reached memory on one branch counts as
  reached wherever it is written: `var result = add ? new List<int>(input) : input; if (add) result.Add(42);`
  is reported, although the write only meets the copy. Write to the copy before the two values meet.
- FP0104 and FP0105 combine assignments across the whole block. Giving a local a fresh value anywhere prevents
  it from standing for reached memory, even for an earlier read. In `var a = input; var b = a; a = new Cell(); b.X++;`
  the write passes. The same boundary applies per tuple element. After `var p = (Items: input, Other: input);`,
  assigning a new list to `p.Item1` anywhere in the block leaves writes through `p.Items` silent, while writes
  through `p.Other` still report. Give each fresh value a local of its own when the distinction matters.
- During construction, FP0104 and FP0105 follow an own field to the values that the constructor and the field's
  initializer store in it. A value that a chained constructor (`: this(…)`) stores, or an initializer in another
  file of a partial type, counts as created by the construction, so a write through it passes.
- FP0302 accepts the guards its fragment can prove ("FP0302: partial members"). A condition outside the
  fragment is no guard, so the use is reported: `i * 2 < n`, a `&` in place of `&&`, a call such as `IsValid(i)`,
  `Count()` in place of `Count`, a test on a pattern variable or on another local that holds the same value, a test
  that relates the index to a variable other than a subject (the two indices of a two-pointer loop), an element of
  an element (`grid[r][c]`), a `for` loop that steps by a variable, the counter of a `while` loop, which has no
  known fact, and a `decimal` divisor with a fractional offset (`d - 0.5m`). A path condition of more than 1024
  atoms is no guard either. A search position has its range where the use reads the call, a local assigned once by
  it or by such a local, or a `for` variable that starts there: a pattern variable, a field, a local written again,
  a search of another expression such as `text.AsSpan().IndexOf(':')` against `text`, a write to the collection
  between the search and the use, also inside the arguments of either, and `IndexOf` of a list or an immutable
  collection leave `r` without an upper bound. A sequence search that compares by culture, takes a non-constant needle
  or takes a `SearchValues<string>` still gets only `r <= n`, so after
  `var at = text.IndexOf("://", StringComparison.InvariantCulture);` the use `text.Substring(at + 3)` under `at >= 0`
  reports (a culture can ignore characters in the needle and match above `n - 3`); test `at + 3 <= text.Length` as
  well, or use an ordinal comparison. Rewrite such a test in the fragment, or use a total alternative. The rule reads `+`
  and `-` as mathematical integers, so a test that holds because its arithmetic overflows, such as
  `k + 1 <= c.Length` for `k = int.MaxValue` or `d - int.MinValue < 0` for `d = 0`, is at the numeric limit below.
- FP0303 (b) relies on nullable annotations.
- FP0405 reads the result types that a member writes, the values its caller receives. A flag tuple that a field,
  a parameter or a local holds, or that `var` or a lambda without a written return type infers, is left to the
  author. So are `bool?` next to a value, whose element type is `Nullable<bool>`, and `System.Tuple<…>`, a class that
  C# does not treat as a tuple type.
- Totality stops at the numeric limit. An operation that fails only at the edge of a numeric or representable
  range is left to the author: `decimal` and `checked` arithmetic, `Math.Abs(int.MinValue)`, `int.MinValue / -1`,
  a sum that overflows, a date beyond year 9999. Reporting these would flag every `decimal` sum in money code. The
  member table gives such members the class `limit`, which no rule reports (`Math.Abs(int)`, `DateTime.AddDays`,
  `Enumerable.Sum`, `StringBuilder.Append` past its default `maxCapacity` of `int.MaxValue`). C# counts the
  arithmetic and the conversions of `decimal` as predefined, so they carry no operator method and the table's
  `decimal` operator rows reach no C# expression: `(int)amount` passes, although it throws outside the `int` range.
- A member of a Pure type without a signal in the reference pack has no row in the member table and is trusted,
  as is every member of a type named in `fprog_pure_apis`. Such a member can fail: as of the 11.0.100 reference
  pack, `new DateOnly(year, month, day)` documents no exception and has no row. A gap of this kind closes with a
  row in `scripts/member_hand_candidates.tsv`, as the span overloads of `Encoding.GetString`, `GetCharCount` and
  `GetByteCount` got theirs on 2026-12-01.
- A fact decides what it reads at the call. A format, key or comparer that arrives in a variable, a key computed by
  an expression, a selector other than a lambda that returns its parameter or one member of it, a comparer outside the
  known ones, and a source with a spread leave the fact unknown, so the use reports: `value.ToString(format, provider)`,
  `names.ToDictionary(name => name, …)` over a parameter, `pairs.ToDictionary(pair => pair.Key + "x", …)`.
  `Array.Sort(keys, items)` and `span.Sort(keys, items)` fail when the arrays differ in length, which no fact states,
  and report at every use, as do the non-generic `Array.Sort(Array)` and `ArrayList.Sort()`, whose element type the
  call does not show. `SingleOrDefault` reports, since two matches throw. No fact reads the state of a builder:
  `builder.MoveToImmutable()` reports also after as many `Add` calls as the capacity. `replacing` reads the receiver as
  the call writes it: `Encoding.UTF8.GetString(bytes)` stays silent, while `var utf8 = Encoding.UTF8;
  utf8.GetString(bytes)`, an encoding from a field or parameter, `new UTF8Encoding()` (whose default fallback also
  replaces) and `Encoding.GetEncoding(name)` report. The overloads of `Encoding` with an index and a count or a
  destination span keep reporting with any encoding, since their precondition would name the size of an argument
  other than the first, and so do the pointer overloads, next to FP0107. `TryGetBytes` and `TryGetChars` answer a
  short destination with false, so `Encoding.UTF8.TryGetBytes(chars, bytes, out var written)` stays silent. `empty` reads the receiver the same way:
  `ImmutableSortedDictionary<string, int>.Empty.WithComparers(comparer)` stays silent, while a local that holds
  `Empty` reports.
- `comparer` relies on nullable annotations, as FP0303 (b) does. In code without them, a comparer other than a
  constant or a new object proves nothing, so `list.Sort(comparer)` over a type without `IComparable` reports there;
  over a comparable type the comparer is not needed. A type parameter counts as comparable by its
  `IComparable<T>` constraint; the code that supplies the type argument is trusted, as for every type parameter.
- FP0102 knows a hash-ordered collection by its static type. Behind an interface such as `IImmutableSet<T>`,
  `IReadOnlySet<T>` or `IReadOnlyDictionary<TKey, TValue>` it is unknown, so the rule reports the conversion to the
  interface, also when the code that receives it tests membership alone: `Has(names)` for
  `bool Has(IReadOnlySet<string> set)`. Type such a parameter as the collection. A `foreach` reports whatever its body
  does with the elements, a sum included; `Sum` itself is order-free. The rule judges a key by its type and trusts the
  comparers: an equality comparer passed to the collection can hash by a seed, and a comparer that treats distinct
  strings as equal (`StringComparer.OrdinalIgnoreCase`, a culture) keeps the first of them in hash order, in a sort or
  in `Min` and `Max`. A record struct from a referenced assembly counts as varying, since the compiler imports no
  private fields from metadata.
- FP0106 reads the key type of a sorted collection where it is created. A key typed `object`, an interface or a type
  parameter can hold strings and is not read, nor is the non-generic `System.Collections.SortedList`, whose default
  comparer also compares strings by the current culture. Setting `KeyComparer` on a builder that `CreateBuilder`
  made without a comparer leaves the report at `CreateBuilder`; pass the comparer there.
- A provider decides the culture of a call that takes one, and FP0102 takes it at its word: `double.Parse(text,
  DateTimeFormatInfo.InvariantInfo)` passes, although that provider leaves numbers to the current culture.
- Format and constant facts are decided by the runtime that runs the compiler, .NET 11 with the pinned SDK, and a
  sample stands for every value of its type: whether a format is valid does not depend on the value, apart from the
  edge of a representable range (the numeric limit below). `DateOnly`, `TimeOnly`, `Half`, `Int128`, `UInt128`,
  `nint`, `nuint` and the types of `System.Numerics` other than `BigInteger` and `Complex` have no sample, so their
  format rows report at every use; as of the 11.0.100 reference pack, `DateOnly.ToString(format)` and `DateOnly.TryParseExact` have no
  row. `ParseExact` keeps reporting with a valid constant format, since it throws on text that does not match.
- Hidden-unless conditions exist for `DateTime.ToString(format, provider)` and the `TryParseExact` overloads of
  `DateTime` and `DateTimeOffset`. Other `hidden` rows report at every use, among them `DateTime.ToString(format)`,
  `ParseExact` and the `CultureInfo` lookups by name.
- Results of transcendental floating-point functions (`Math.Sin`, `Math.Exp`, `Math.Pow`, …) can differ in their
  last bits between platforms. The member table gives them no `hidden` class, it records their failures at most, and
  no rule reports the difference.
- The member table rests on measurement as of 2026-11-30: two independent classification passes per member, runs
  of the disputed members in processes with other time zones and cultures, and a reflection sweep that called every
  row with edge inputs in three such processes. The sweep could not call 494 rows whose parameters are spans,
  pointers or byref-like types; those rows rest on the two passes. Three blind samples, each measured afresh, found
  a wrong class or precondition in 3 of 120 rows (2.5 %), 4 of 100 (4 %) and 3 of 100 (3.0 %), 10 of 320 in all;
  each pattern behind an error was then corrected across the table. A remaining error reports correct code or
  leaves a failing use silent; correct its row, and `make member-table` checks the format.
- A value returned in place of a failure, such as `-1`, `0m` or `""`, looks like any other value. No rule tells
  it from a real result.
- FP0901 reports switches in source. `[assembly: SuppressMessage("…", "FP0901")]` or `[module: …]` without a target
  switches FP0901 off for the whole compilation, its own finding included, since the compiler applies such a
  suppression to findings without a location as well (`FP0901_AssemblySuppressionOfItselfSilencesTheRule_NoReport`).
  The README gives a one-line CI check that fails when a C# file holds a string that starts with `FP0901`.
- The consuming project's switches live in `.editorconfig`, `.globalconfig`, the project file and `Directory.Build.*`: a
  severity, `<NoWarn>`, `<WarningsNotAsErrors>`, `<TreatWarningsAsErrors>`, and the analyzers a project references, a
  `DiagnosticSuppressor` among them. FP0901 reads none of these files; the README names them as the files to review
  after an agent has worked on the repository.
- Removing `[Fprog.FunctionalCore]` from a type takes it out of the core, and the core rules with it. The README
  leads with `[assembly: Fprog.FunctionalCore]` on the project that owns the domain, where no per-type attribute
  exists to remove; the per-type attribute is the form for a project that mixes core and shell types.
- The analyzers other than FP0901 skip generated code (`GeneratedCodeAnalysisFlags.None`). FP0901 reports
  `[GeneratedCode]` (including `[assembly:]` and `[module:]`, only where the walk through symbols with one
  declaration reaches it), `<auto-generated>` headers and generated file names that cover a declaration carrying
  `[Fprog.FunctionalCore]` in the same declaration part, in source. What stays a boundary: a file with
  `generated_code = true` in `.editorconfig` or `.globalconfig` (the consuming project's switch), marks over code
  without `[Fprog.FunctionalCore]` in the marked declaration part (the generated part of a partial type whose attribute
  stands in the hand-written part, and everything under `[assembly: Fprog.FunctionalCore]` alone), and the package's
  `FprogTypes.cs` (exempt from the header check only when it declares only its six types, and not counted as a user
  core type for `[assembly:]` or `[module:]` `[GeneratedCode]`). A `[GeneratedCode]` on a backing field, primary
  constructor, parameter, return value, local function, lambda, foreign target or stopped by a multi-part type removes
  no findings (Roslyn 5.12.0) and is not reported.
- A record's copy constructor is protected by the language (CS8878), so a record union can be copied by a subtype
  that FP0403 reports in its own project.