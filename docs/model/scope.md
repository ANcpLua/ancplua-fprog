# Scope

- **Core** is every type annotated `[Fprog.FunctionalCore]`, the types nested inside it, and every type of an
  assembly annotated `[assembly: Fprog.FunctionalCore]`. The attribute is matched by metadata name
  (`Fprog.FunctionalCoreAttribute`), in source and in referenced assemblies. It applies to assemblies, classes,
  structs, interfaces, enums and delegates. The package compiles it into the consuming project from
  `contentFiles/FprogAttributes.cs`; `FpAnalyzerTestHost` and `demo/Fprog.Annotations.cs` declare the same
  ([PACKAGE.md](../PACKAGE.md)).
- A **union** is (a) a type whose `ITypeSymbol.IsUnion` is true, or (b) a class or record with the `closed`
  modifier at a constructed type where `GetClosedDerivedTypeInfo(ct).IsComplete` is true. Its **cases** are
  (a) its `ITypeSymbol.UnionCaseTypes`, (b) its direct subtypes. A closed case with a complete case list stands
  for its direct subtypes, also when it is a hand-written union itself.
- A **union value** is an expression whose type is a union, `Nullable<T>` of a union, or a type parameter
  whose most derived class constraint, including constraints inherited through other type parameters, is closed
  and has a complete case list. A union value that a cast or an implicit conversion turned
  into a base type, an interface or `object` at the head of a `switch`, `is` or `as` still counts as that union value.
  For FP0501, FP0502 and FP0503, so does what its `Value` property holds (`choice.Value`, also through `?.` and
  `IUnion`), except where code inside the union's own type reads it. A `Value` copied into a local first is not
  followed.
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
