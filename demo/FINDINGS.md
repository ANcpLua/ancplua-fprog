# Known gaps

A real bug that the rules do not report goes into `KnownGaps/<Rule>_<Case>.cs`, with one entry here that says why
the rule stays silent and what would close the gap.

The entries below come from a review of commit `eb338ac` on 2026-11-28. Each case has an id (A1, B2, ...). A case
was compiled inside a type marked `[Fprog.FunctionalCore]`, got no finding, and was then run where the entry says
"ran". The run-time results are from SDK 11.0.100 on linux-x64.

Four more cases from the same review are boundaries and stand in [docs/BOUNDARIES.md](../docs/BOUNDARIES.md):
B1 `Math.Abs(int.MinValue)`, B10 `checked(a + b)` and B11 `decimal` multiplication fail only at the numeric limit
(`limit` rows of the member table, or built-in operators); D2 returns a sentinel value.

The member table closed B2 to B9, B12 to B15 and C1 to C7 on 2026-12-01. Their files moved to `UnhappyPath` and
`HappyPath` under the same names. FP0405 closed D1 on 2026-12-01: `Fp0303_FlagTuple.cs` became the pair
`Fp0405_FlagTuple.cs`. FP0901 closed D3 and D4 on 2026-12-01: `Fp0302_SilencedByPragma.cs` and
`Fp0301_SilencedBySuppressMessage.cs` became the pairs `Fp0901_SilencedByPragma.cs` and
`Fp0901_SilencedBySuppressMessage.cs`. FP0102 closed C9 and C10 on 2026-12-01: `Fp0102_HashOrder.cs` became a pair.
FP0106 closed S1 to S3 on 2026-12-01: `Fp0106_SortedCollectionDefaultComparer.cs` became a pair. FP0304 closed B16 and
B17 on 2026-12-01: `Fp0302_DefaultImmutableArray.cs` became the pair `Fp0304_DefaultImmutableArray.cs`. FP0203,
applied to every core type, closed C0, C8, E1 to E3 and G1 on 2026-12-01: `Fp0203_MutableStaticCollection.cs` and
`Fp0203_MutableCollectionInClass.cs` became pairs, and `Fp0105_StaticMemberHandsOutStaticState.cs` became the pair
`Fp0203_StaticMemberHandsOutStaticState.cs`. FP0901 closed G2 on 2026-12-04: `Fp0901_GeneratedCodeAttribute.cs`
became a pair, and FP0901 now reports the marks of generated code over a declaration that carries
`[Fprog.FunctionalCore]` (docs/rules/FP0901.md). FP0302 closed P1 and P2 on 2026-12-04, the day the audit of the pair
`Fp0104_OutArgument` found them (docs/EVAL.md, "Ten pairs"): `Fp0302_PositionalElementWrite.cs` became a pair, and
FP0302 now reports a positional element write as it reports the read (docs/rules/FP0302.md).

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

## The parser behind `Uri.TryCreate` (FP0102)

Found on 2026-12-04 by the review of the pair `Fp0302_ThrowingConstructors` (docs/EVAL.md, "Ten pairs"), whose twin
builds `Link` with `Uri.TryCreate` as FP0302's text for `new Uri(text)` says.

### `Fp0102_UriTryCreate.cs` (U1)

- **Happens:** `Uri.TryCreate(text, UriKind.Absolute, out _)` reads what `new Uri(text)` reads: measured on macOS with
  SDK 11.0.100, `"/etc/hosts"`, `"C:\temp\a.txt"` and `"\\server\share"` give `file:` addresses, and a scheme that
  `UriParser.Register` adds changes how its text parses. FP0102 reports `new Uri(text)` for `hidden(platform)` and
  `hidden(global)`.
- **Silent because:** `TryCreate` has no row in the member table: its type has no method `Create` to pair it with, and
  its documentation names no exception, so it is no candidate (docs/model/purity.md, "The member table"). The row of
  `new Uri(string)` names `TryCreate` as its instead, so the fix the message suggests keeps the hidden input.
- **Closes it:** a row for `Uri.TryCreate` in `scripts/member_hand_candidates.tsv` with `hidden(platform)` and
  `hidden(global)` and a hidden-unless condition for the addresses that read neither (the forms "Constant members"
  lists), and an instead text for `new Uri(string)` that names a check of the scheme first.
