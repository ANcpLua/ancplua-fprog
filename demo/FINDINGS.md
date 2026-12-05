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
FP0302 now reports a positional element write as it reports the read (docs/rules/FP0302.md). FP0102 closed U1 on
2026-12-04: `Fp0102_UriTryCreate.cs` became a pair, and `Uri.TryCreate` and `Uri.IsWellFormedUriString` now carry
`hidden` rows (with `address(...)` on the string-only overloads and `IsWellFormedUriString`) in the member table
(docs/rules/FP0102.md). The member table closed H1 and H2 on 2026-12-05, the last open cases: integrating the table on
2026-12-01 had left 219 of its 703 `effect` members without a rule that reports their write (read against commit
`64efc5e`), among them `BinaryPrimitives.WriteInt32LittleEndian` into the caller's span (H1) and
`Encoding.RegisterProvider` (H2). Each `effect` row now names what it writes, `effect(this)`, `effect(<parameter>)` or
`effect(global)`; FP0104 and FP0105 report the receiver and the arguments, FP0102 the process-wide state
(docs/model/purity.md). `Fp0104_EffectWithoutOwner.cs` became the pairs `Fp0104_EffectRowWrite.cs` and
`Fp0102_ProcessWideStateChange.cs`. No case is open.
