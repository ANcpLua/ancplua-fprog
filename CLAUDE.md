# ancplua-fprog: playbook

Roslyn analyzers that hold C# 15 code to functional-programming rules.

This file and the files it names describe the product **as it shall be**. Each rule's file under `docs/rules` says what
the rule reports and where, and `docs/model` holds what several rules share. That text is the source of truth for its
rule: when a rule changes, rewrite its file in the same change, so the text shows the current state and stays one
coherent text. `docs/SPEC.source.md` gives the ideas behind the rules and `docs/ROSLYN.source.md` maps rules to Roslyn
APIs; both follow the rule files.

This file loads into every session that starts in the repository, also one that works on something else, so it holds
what every task needs and points to the rest. Until 2026-12-04 it held the whole catalog in 127,985 bytes; `make docs`
keeps it under 22,000.

## Goal

Every rule in the catalog reports each bug of its kind and stays silent on correct functional code.

- A gap is closed at its root: replace the model that produced it, then delete every piece of code, test and text
  that the new model makes unnecessary.
- You own every file in this repository: analyzers, tests, test host, fixtures, demo, docs, Makefile, this file.
  Git history is the archive, so the working tree holds only the current design.
- A rule is done when its tests pass, its demo pair shows the expected counts and `make check` exits 0.

## Environment

- .NET SDK `11.0.101`, pinned in `global.json`. The analyzed code is C# 15 on .NET 11. C# 15 is the default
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
- The C# 15 facts the rules build on, each with what it means for a rule, are in
  [docs/model/csharp-15-facts.md](docs/model/csharp-15-facts.md).

## Commands

| Command | What it does |
| --- | --- |
| `make tools` | Restores the pinned local tools `jb` and `ref` |
| `make member-table` | Regenerates the member candidates from the pinned SDK and checks `Shared/MemberTable.tsv` against them ([The member table](docs/model/purity.md#the-member-table)) |
| `make docs` | Checks that the catalog below, the rule files under `docs/rules` and release tracking name the same rules with the same category, severity and title, that every link in this file, `README.md`, `demo/FINDINGS.md` and under `docs` resolves, and that this file stays under 22,000 bytes |
| `make build` | Builds the solution with warnings as errors |
| `make test` | Runs all tests |
| `make test-rule RULE=FP0302` | Runs the tests of one rule's class (`Fp0302Tests`) in the test project with an MSTest filter |
| `make warnings` | Runs `ref warnings --gate -c Release`: the build and Rider's inspections (the pinned `jb`) under the shared rule set. Prints each warning and error with its rule and engine, and passes with none ([Warnings](#warnings)) |
| `make verify-dll` | RefTrace: the analyzer DLL is free of Workspaces, reflection and dynamic code |
| `make check` | `member-table`, `docs`, `build`, `test`, `warnings` and `verify-dll`. Work is done when this exits 0 |
| `python3 demo/count.py` | Builds `demo/` and compares every diagnostic with its `// expect:` comment and with release tracking ([demo/README.md](demo/README.md)); ends with `RESULT: everything as expected` |
| `python3 scripts/member_candidates.py` | Prints the member candidates of the pinned SDK with their signals and documented exceptions |
| `make pack` | Packs `ANcpLua.Fprog.Analyzers` into `artifacts/package` |
| `make playground` | Packs and tests the NuGet consumer happy and unhappy paths and the two consumers that pin the default severities, in temporary storage |
| `make release` | Tests an intentional release commit on clean local main, then pushes the checked SHA to the canonical main |
| `make eval` | Measures the messages: a headless agent fixes each UnhappyPath file from its findings, with (arm B) or without (arm A) the README's `CLAUDE.md` block, and the fix is compared with its HappyPath twin. Parameters, runners, API keys and cost limits are in [docs/EVAL.md](docs/EVAL.md). Outside `make check`, since it spends tokens and its result varies between runs |

While you change one rule, iterate with `make test-rule RULE=FP####`, which builds the test project and runs that
rule's class. Measured on 2026-12-05 after touching an analyzer file: 10 s for `Fp0302Tests` (262 tests). `make check`
took 51 s on 2026-12-10 with the member table, the docs check, the build, all 1,744 tests, the warnings step (28 s of
it) and RefTrace. `make test-rule` builds without `-warnaserror` and skips the warnings step, so run `make check` once
before you hand the work over.

## Warnings

What the compiler, the .NET analyzers and Rider report as a warning comes from the shared rule set. The root
`Directory.Build.props` names `ANcpLua.NET.Sdk` as an MSBuild SDK (`<Sdk Name="ANcpLua.NET.Sdk"/>`, version pinned in
`global.json` under `msbuild-sdks`; 6.0.0 since 2026-12-11). It brings the rule set and, where a project sets none,
the defaults `Nullable` and `ImplicitUsings` enable, `LangVersion` latest, `GenerateDocumentationFile`, `Features`
strict and warnings as errors in Release and CI; the set's spec is `docs/specs/shared-rule-set.md` in
`ANcpLua/ANcpLua.NET.Sdk`. It reaches the two projects of the solution and `scripts/eval/EvalTool`. `demo/` and the
Playground each have a `Directory.Build.props` of their own, which MSBuild reads instead of the root one, so neither the
SDK nor the set reaches their builds.

- `make warnings` fails on each warning or error of either engine. `dotnet tool run ref warnings -c Release` lists
  them with the engine and a link to the rule, and `--files <file>...` limits the list to the files you changed.
- Fix a finding by a text edit where it is reported, then run again: the set holds only rules whose fix is such an
  edit, and the second run shows whether the fix brought a new finding.
- A rule that is wrong for this repository is switched once, in a root `.editorconfig` under `[*.cs]` with the reason
  in a comment above the key, so the decision stands in one place instead of a suppression at each finding. On
  2026-12-10 there is no such deviation, and so no such file.

## Where the rules are written down

Read a rule's file and the files it links before you change or review that rule. A task that touches no rule needs none
of them.

| File | Holds |
| --- | --- |
| `docs/rules/FP####.md` | One rule: what it reports, the exact span, its forms, exemptions and measurements |
| [docs/model/scope.md](docs/model/scope.md) | Core, union, union value, where each rule applies, and why a rule has its category and severity |
| [docs/model/purity.md](docs/model/purity.md) | The purity classes, the Pure list, `fprog_pure_apis` and the member table: classes, preconditions, facts, lookup and gate |
| [docs/model/reach.md](docs/model/reach.md) | Reached from a parameter, reached from a field, mutating call, construction (FP0104, FP0105, FP0203) |
| [docs/model/entry-rule.md](docs/model/entry-rule.md) | Where a Shell or Async value is reported, and what anchors an expression (FP0801, FP0802) |
| [docs/model/csharp-15-facts.md](docs/model/csharp-15-facts.md) | What the compiler does with unions, closed classes and the memory-safety preview, as observed with the pinned SDK |
| [docs/BOUNDARIES.md](docs/BOUNDARIES.md) | What the rules leave to the author, stated so nobody mistakes it for coverage |
| [docs/PACKAGE.md](docs/PACKAGE.md) | The NuGet package, its source files, the Playground consumers and the version rule |
| [docs/PUBLISHING.md](docs/PUBLISHING.md) | A release: the marked commit on `main`, the tag, nuget.org and the GitHub release |

## Rule catalog

**At**, the exact span of a diagnostic that the tests mark, stands in each rule's file under `docs/rules/`.

| ID | Category, severity | Title |
| --- | --- | --- |
| [FP0101](docs/rules/FP0101.md) | `Functional`, Error | Return a value in place of void in the functional core |
| [FP0102](docs/rules/FP0102.md) | `Functional`, Error | Take every input of the functional core as an argument |
| [FP0103](docs/rules/FP0103.md) | `Functional`, Error | Return every output as part of the result in the functional core |
| [FP0104](docs/rules/FP0104.md) | `Functional`, Error | Return a changed copy instead of writing through a parameter |
| [FP0105](docs/rules/FP0105.md) | `Functional`, Error | Keep state as constructed and return a new instance |
| [FP0106](docs/rules/FP0106.md) | `Functional`, Error | Pass the culture or comparer explicitly |
| [FP0107](docs/rules/FP0107.md) | `Functional`, Error | Use spans in place of pointers and unsafe code in the functional core |
| [FP0201](docs/rules/FP0201.md) | `Functional`, Error | Keep fields and primary-constructor parameters immutable in the functional core |
| [FP0202](docs/rules/FP0202.md) | `Functional`, Error | Use init or get-only properties in the functional core |
| [FP0203](docs/rules/FP0203.md) | `Functional`, Error | Hold immutable collections in the functional core |
| [FP0301](docs/rules/FP0301.md) | `Functional`, Error | Return failures as values in the functional core |
| [FP0302](docs/rules/FP0302.md) | `Functional`, Error | Use total operations in the functional core |
| [FP0303](docs/rules/FP0303.md) | `Functional`, Error | Represent missing results explicitly in the functional core |
| [FP0304](docs/rules/FP0304.md) | `Functional`, Error | Create an empty ImmutableArray<T> with [] or ImmutableArray<T>.Empty |
| [FP0401](docs/rules/FP0401.md) | `Functional`, Error | Declare a core class sealed, static or closed |
| [FP0403](docs/rules/FP0403.md) | `Unions`, Warning | Declare a closed class case sealed or closed |
| [FP0404](docs/rules/FP0404.md) | `Unions`, Warning | Construct a union from a case |
| [FP0405](docs/rules/FP0405.md) | `Functional`, Error | Return a union instead of a flag tuple |
| [FP0501](docs/rules/FP0501.md) | `Unions`, Warning | Write one arm or label per union case instead of a catch-all |
| [FP0502](docs/rules/FP0502.md) | `Unions`, Warning | Handle every case of a union in a switch statement |
| [FP0503](docs/rules/FP0503.md) | `Unions`, Warning | Match union cases in a switch |
| [FP0601](docs/rules/FP0601.md) | `Functional`, Error | Work through the static type instead of testing the runtime type |
| [FP0701](docs/rules/FP0701.md) | `Functional`, Error | Capture a variable that is assigned once, or pass the value in |
| [FP0801](docs/rules/FP0801.md) | `Functional`, Error | Keep Shell types and locks outside the functional core |
| [FP0802](docs/rules/FP0802.md) | `Functional`, Error | Keep asynchronous work outside the functional core |
| [FP0803](docs/rules/FP0803.md) | `Functional`, Error | Keep implementations of core types in the functional core |
| [FP0901](docs/rules/FP0901.md) | `Functional`, Error | Switch rules off in .editorconfig, not in the source of the functional core |

IDs FP0402 and FPS001 are retired and stay unused: `closed` gives the compiler the knowledge that the private
constructor and the suppressor used to imitate.

## Conventions

- One analyzer per rule: `ANcpLua.Fprog.Analyzers/Rules/Fp####<Name>Analyzer.cs`. Shared models live in
  `ANcpLua.Fprog.Analyzers/Shared/`: `CoreScope`, `Purity`, `EntryRule`, `UnionModel`, `Mutators`, `LocalAliases`,
  `MutationRoots`, `PartialUseGuards`, `HashOrder` (hash-ordered collections, stable keys and order-free uses),
  `SortedCollections` (the sorted collections and the comparer a sort uses), `MemberTable` (the rows of
  `MemberTable.tsv` and their preconditions), `MemberFacts`, `FormatFacts` and `DistinctKeys` (the facts of a
  precondition), `ConstantMembers` (the members run at analysis time), `MemberUses` (the rows an operation uses, where
  to report and the arguments), `SystemTypes` (numeric kinds, LINQ operator classes and the System namespaces),
  `FprogAttributes` (the Fprog markers, matched by full metadata name) and `MemberSyntax` (names and element accesses
  read from syntax). `PartialUseGuards` is one partial class in a file per concern:
  `PartialUseGuards.cs` (subjects, bad states, known facts), `.PathCondition.cs`, `.Conditions.cs` (reading
  conditions), `.Stability.cs`, `.Body.cs` (the index of writes and changes in a member body), `.Preconditions.cs`
  (a member table precondition over the arguments of a use), `.Positions.cs` (the range of a search position) and
  `.Search.cs` (formulas and the search for a bad state).
- Descriptors come from `FpDescriptors`, enabled by default, with the category and severity of where the rule applies
  ([Scope](docs/model/scope.md)): `FpDescriptors.Functional` gives category `Functional` and severity `Error`, `FpDescriptors.Unions`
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
  form in a rule's **Reports** has a `_Reports` test, and each exemption and each neighbouring correct form has a
  `_NoReport` test. Test sources are C# 15 and parse with `LanguageVersion.CSharp15`; a test asks for `Preview`
  only to reach the memory-safety preview. The host switches the other rules off through the compilation options,
  which leave a rule tagged `NotConfigurable` in place, so it runs such a rule in its own tests and in
  `VerifyAllAsync`, and there skips the testing library's pass that adds `#pragma warning disable <rule>` and expects
  every finding to go away. Unions are `union` declarations and `closed` records. Every rule that
  reads a union or a core type has a test where that type comes from a referenced assembly.
- Demo: every case is a pair of an UnhappyPath file, whose reported lines end in `// expect: <ID>`, and its
  HappyPath twin, which does the same job correctly and stays silent under every rule. An UnhappyPath file holds only
  the bugs its findings report, so the twin fixes those and keeps the file's public members and every other value:
  `make eval` compares an agent's fix with it. [demo/README.md](demo/README.md) has the layout and what `count.py`
  checks; `demo/KnownGaps/` holds real bugs that still pass, each with its reason in `demo/FINDINGS.md`.
- Spawn as many subagents as useful.
