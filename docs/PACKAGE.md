# Package and release

- The product is the NuGet package `ANcpLua.Fprog.Analyzers`, packed from `ANcpLua.Fprog.Analyzers/ANcpLua.Fprog.Analyzers.csproj`. It
  holds the analyzer DLL under `analyzers/dotnet/cs`, the source files `FprogAttributes.cs` and `FprogTypes.cs` under
  `contentFiles/cs/any/Fprog/`, `README.md` and `LICENSE`. It has no `lib/` folder and no dependencies, because the
  compiler provides Roslyn.
- `ANcpLua.Fprog.Analyzers/contentFiles/FprogAttributes.cs` compiles `Fprog.FunctionalCoreAttribute` into the consuming project
  as an internal type; `FPROG_NO_ATTRIBUTES` leaves it out. It declares the same targets as
  `FpAnalyzerTestHost.AnnotationsSource` and `demo/Fprog.Annotations.cs`. Change the three together.
- `ANcpLua.Fprog.Analyzers/contentFiles/FprogTypes.cs` compiles `Fprog.Option<T>`, `Fprog.Result<T, TError>` and
  `Fprog.EquatableArray<T>` into a project that defines `FPROG_TYPES`; how a consumer uses them, and why only the
  domain project defines the symbol, is in the README ([No value](../README.md#no-value)). Each union case is a
  `readonly record struct`, every type `public` and `[Fprog.FunctionalCore]`.
  The file carries an `auto-generated` header, so a consumer's analyzers leave it alone, and FP0901 exempts it from
  the header check only when the file is named `FprogTypes.cs` and declares only these eight types; `PackageSourceTests`
  hold its declarations and their uses to every rule and the compiler's warnings, in one project and across a
  reference assembly. The surface stays at these eight types: `Option<T>` is a custom `[Union]` readonly struct whose
  `default` is `None` (no `HasValue`, non-boxing `TryGetValue` accessors, and `IsSome`, `Or`, `Map`, `Bind`, `OkOr`),
  `Result<T, TError>` is a `union` with `Map` and `Bind`, and `EquatableArray<T>` (with its `EquatableArray`
  collection builder) is a value-equatable immutable array whose `default` is empty, all held to the same analyzer and
  runtime tests.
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
- A release, and its recovery, follow [PUBLISHING.md](PUBLISHING.md).
- `VersionPrefix` in the project file is the next version. A new or wider rule can break a build that treats
  warnings as errors, and a higher default severity can break any build, so such a change is a minor version below
  1.0 and a major version from 1.0 on. A row of the member table that makes FP0302, FP0102, FP0104 or FP0105 report
  a use for the first time is such a change: these rules report as errors, so the row can fail a build after an
  update. From 1.0 on a raise of the SDK pin that brings reporting rows is therefore a major version as well. A row
  that reports fewer uses, or changes only its instead, is not. The CHANGELOG lists the members that report for the
  first time.
- `make verify-dll` runs RefTrace, the local tool `ref`. `dotnet-tools.json` pins its version, and `make tools`
  restores it from nuget.org, the only package source in `nuget.config`.
