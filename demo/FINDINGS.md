# Known gaps

A real bug that the rules do not report goes into `KnownGaps/<Rule>_<Case>.cs`, with one entry here that says why
the rule stays silent and what would close the gap.

The entries below come from a review of commit `eb338ac` on 2026-11-28. Each case has an id (A1, B2, ...). A case
was compiled inside a type marked `[Fprog.FunctionalCore]`, got no finding, and was then run where the entry says
"ran". The run-time results are from SDK 11.0.100 on linux-x64.

Four more cases from the same review are boundaries and stand in "Boundaries" in [AGENTS.md](../AGENTS.md):
B1 `Math.Abs(int.MinValue)`, B10 `checked(a + b)` and B11 `decimal` multiplication fail only at the numeric limit
(`limit` rows of the member table, or built-in operators); D2 returns a sentinel value.

The member table closed B2 to B9, B12 to B15 and C1 to C7 on 2026-12-01. Their files moved to `UnhappyPath` and
`HappyPath` under the same names.

## Totality (FP0302)

### `Fp0302_DefaultImmutableArray.cs` (B16, B17)

- **Happens:** ran. `default(ImmutableArray<decimal>)` wraps a null array: `Length` and a list pattern throw
  `NullReferenceException`.
- **Silent because:** FP0404 reports the empty value of a union, FP0303 reports `default` as a result. `default`
  as an argument for an `ImmutableArray<T>` is neither.
- **Closes it:** a rule that reports creating the default `ImmutableArray<T>` in the forms FP0404 knows.

## Purity (FP0102, FP0106)

### `Fp0102_HashOrder.cs` (C9, C10)

- **Happens:** ran three times in separate processes. `string.Join(",", names)` over an `ImmutableHashSet<string>`
  gave three orders, and the first key of an `ImmutableDictionary<string, int>` differed each time. A set of
  `(int, int)` tuples and a `FrozenSet` of records with a string member behave the same.
- **Silent because:** FP0102 reports calls to `GetHashCode`. Enumerating a collection that is ordered by hash codes
  calls nothing the rule knows.
- **Closes it:** a rule that reports enumerating a hash-ordered collection whose key hash changes between
  processes, unless the use gives the same result for every order.

### `Fp0106_SortedCollectionDefaultComparer.cs` (S1 to S3)

- **Happens:** ran. `ImmutableSortedSet.Create("z", "ä", "a", "B")` enumerates as `a,B,z,ä` under sv-SE and as
  `a,ä,B,z` under de-DE. With `StringComparer.Ordinal` it is `B,a,z,ä` everywhere.
- **Silent because:** FP0106 covers `OrderBy`, `Sort` and `BinarySearch` with the default comparer. Creating a
  sorted collection of strings without a comparer is not on its list.
- **Closes it:** FP0106 also reports every way of creating a sorted collection with a string key and no comparer.

## Immutability (FP0203)

### `Fp0203_MutableStaticCollection.cs` (C0, C8, E2, E3)

- **Happens:** any code outside the core can add to the list or the dictionary, and the core reads the result.
- **Silent because:** FP0203 checks records and readonly structs. The fields are `readonly`, so FP0201 and the
  static-state check of FP0102 pass them.
- **Closes it:** FP0203 applies to the fields and properties of every core type, static ones included.

### `Fp0203_MutableCollectionInClass.cs` (E1)

- **Happens:** the caller keeps the list it passed to the constructor and can change it afterwards.
- **Silent because:** FP0203 checks records and readonly structs, and `Cart` is a sealed class.
- **Closes it:** the same widening of FP0203.

## State after construction (FP0105)

This case comes from hardening commit `8052881` on 2026-12-01, after a third adversarial review of FP0302's
reliance on the other rules.

### `Fp0105_StaticMemberHandsOutStaticState.cs` (G1)

- **Happens:** ran on 2026-12-01 with SDK 11.0.100 on osx-arm64. `Registry.First()` throws
  `ArgumentOutOfRangeException`: `Reset` clears the static list through `Shared()` after `First` tested its count.
- **Silent because:** FP0104 and FP0105 judge a call by what it receives (AGENTS.md, "Reached from a parameter,
  reached from a field, mutating call"). A static method receives nothing, so its result counts as fresh, although
  it can return a static field's object; a static computed property behaves the same. FP0203 checks records and
  readonly structs, and FP0302 relies on FP0105 for the call to `Reset`.
- **Closes it:** FP0203 applied to every core type, which reports the mutable static collection where it is
  declared (work order 5, part 4, planned next). A model of the static fields followed through the static members
  that return them would close it inside FP0104/FP0105 as well. Taking every static member's result as reached
  would also report every static factory such as `Make().Add(1)`.

## Effects without an owner (FP0104, FP0105)

These cases come from integrating the member table on 2026-12-01. The table gives 703 members the class `effect`.
For 484 of them `Mutators.cs`, an assignment, a `ref` argument or FP0102's static state check reports the write when
it reaches caller-owned or field state; 219 have no owner for all or part of their effect (read 2026-12-01 against
commit 64efc5e). 45 of the 219 write through a pointer or into a Shell type, which FP0107 or FP0801 reports.

### `Fp0104_EffectWithoutOwner.cs` (H1, H2)

- **Happens:** H1 writes four bytes into the span the caller passed; the caller sees them after the call. H2 changes
  which encodings `Encoding.GetEncoding` finds anywhere in the process.
- **Silent because:** FP0104 and FP0105 know a write by the table of mutating members in `Mutators.cs` and by the
  static writers of `Array`, `Buffer` and `MemoryExtensions`. The member table marks both members `effect`, and no
  rule reads that class. FP0302 accepts H1's call because the length test meets its precondition `n >= 4`. The other
  groups without an owner: binary, Base64, hex, text-encoding and text-formatting members that write into a span or
  array argument (131 members), the `Collection` writers missing from `Mutators.cs` (`SortedList.SetByIndex`,
  `CollectionExtensions.InsertRange`), the node argument of `LinkedList<T>.AddFirst(node)` and its siblings,
  `DateTimeFormatInfo.SetAllDateTimePatterns`, and process-wide state (`Encoding.RegisterProvider`,
  `UriParser.Register`, `ClearCachedData`).
- **Closes it:** FP0104 and FP0105 read the `effect` class of the member table and the parameter each effect writes,
  in place of the name list in `Mutators.cs`, and a rule reports a change of process-wide state inside the core.

## Missing results (FP0303)

### `Fp0303_FlagTuple.cs` (D1)

- **Happens:** `(bool Found, string Name)` lets a caller read `Name` without reading `Found`.
- **Silent because:** FP0103 takes `out`, FP0301 takes `throw` and FP0303 takes `T?`. A tuple with a flag is what
  is left, and no rule looks at it. Five HappyPath files return one.
- **Closes it:** `Option<T>` and `Result<T, TError>` unions delivered with the package, and a rule that reports a
  `bool` next to another element in a returned tuple.

## Rules switched off in source

The two files are named after the rule they silence. No rule owns this gap.

### `Fp0302_SilencedByPragma.cs` (D3) and `Fp0301_SilencedBySuppressMessage.cs` (D4)

- **Happens:** one `#pragma warning disable FP0302` or one `[SuppressMessage("Functional", "FP0301")]` removes the
  finding, and the division by zero or the `throw` stays.
- **Silent because:** these are the compiler's own switches, and they work for every analyzer.
- **Closes it:** a rule that reports both inside the core. Tested on Roslyn 5.12.0: a diagnostic tagged
  `NotConfigurable` stays under `#pragma`, `<NoWarn>` and `.editorconfig`; `[SuppressMessage]` on the type removes
  it unless it is reported without a source location; `[assembly: SuppressMessage]` removes it even then.
