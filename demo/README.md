# Demo for ANcpLua.Fprog.Analyzers

One C# file per case, named after the rule and the case it tests. Every case is a pair, and a gap the rules
still miss would stand alone:

| Folder | Content | Must report |
| --- | --- | --- |
| `UnhappyPath/<Case>.cs` | code with a real bug | exactly the lines that end in `// expect: <ID>` or `// expect without location: <ID>` |
| `HappyPath/<Case>.cs` | the same job done correctly | nothing |
| `KnownGaps/<Case>.cs` | real bugs that the analyzers do not report (open decisions, see `FINDINGS.md`) | nothing, on purpose |

The four projects of `Demo.slnx` (the three below and `ReferencedTypes`) compile with the analyzers of this repository (`../ANcpLua.Fprog.Analyzers/ANcpLua.Fprog.Analyzers.csproj` as analyzer
reference), with nullable enabled and .NET 11's default language version, C# 15.

The demo sets no severity, so each finding has its rule's default severity. The rules of category `Functional` run
because of `[Fprog.FunctionalCore]` and report errors, so the UnhappyPath build exits 1 by design; the rules of
category `Unions` run on every union and report warnings. `count.py` checks each finding's level and each rule's
category, default severity and title against the rule's latest row in
`../ANcpLua.Fprog.Analyzers/AnalyzerReleases.*.md`. FP0901 is also tagged NotConfigurable, so `.editorconfig`,
`<NoWarn>` and `#pragma` leave its findings at that severity. It reports a `[SuppressMessage]` without a source
location, because the attribute would suppress a finding inside the symbol it is on; its message names the
attribute's file, line and column. `count.py` counts such a finding at that line, and the line ends in `// expect without location: FP0901`.
The warning-free ReferencedTypes library provides the payment and shipment hierarchies for the FP0502 demos. It is
also the domain project of the FP0405 demo: it defines `FPROG_TYPES`, so it compiles the package's
`Fprog.Option<T>` and `Fprog.Result<T, TError>` from `../ANcpLua.Fprog.Analyzers/contentFiles/FprogTypes.cs`, and
HappyPath and UnhappyPath use them through the project reference.

## Expected numbers

Generated from `python3 demo/count.py --json`.

| Project | Errors | Warnings | Infos |
| --- | --- | --- | --- |
| HappyPath | 0 | 0 | 0 |
| UnhappyPath | 238 | 19 | 0 |
| KnownGaps | 0 | 0 | 0 |

| UnhappyPath by category | Errors | Warnings |
| --- | --- | --- |
| `Functional` (the other rules) | 238 | 0 |
| `Unions` (FP0403, FP0404, FP0501, FP0502, FP0503) | 0 | 18 |
| `Compiler` (CS8509) | 0 | 1 |

| UnhappyPath file | Errors | Warnings | IDs |
| --- | --- | --- | --- |
| `Fp0101_VoidDelegates.cs` | 2 | 0 | FP0101 x2 |
| `Fp0102_GuidCreateVersion7.cs` | 4 | 0 | FP0102 x3, FP0302 x1 |
| `Fp0102_HashCodeAsData.cs` | 1 | 0 | FP0102 x1 |
| `Fp0102_HashOrder.cs` | 2 | 0 | FP0102 x2 |
| `Fp0102_LocalTimeZone.cs` | 3 | 0 | FP0102 x3 |
| `Fp0102_PlatformConstant.cs` | 1 | 0 | FP0102 x1 |
| `Fp0102_ProcessWideStateChange.cs` | 1 | 0 | FP0102 x1 |
| `Fp0102_TimeZoneBehindConversion.cs` | 7 | 0 | FP0102 x5, FP0302 x2 |
| `Fp0102_UriTryCreate.cs` | 1 | 0 | FP0102 x1 |
| `Fp0103_OutputParameter.cs` | 1 | 0 | FP0103 x1 |
| `Fp0104_AliasOfParameter.cs` | 9 | 0 | FP0104 x4, FP0201 x3, FP0203 x1, FP0601 x1 |
| `Fp0104_CallHandsBackParameter.cs` | 4 | 0 | FP0104 x3, FP0302 x1 |
| `Fp0104_ConditionalReceiver.cs` | 4 | 0 | FP0104 x3, FP0201 x1 |
| `Fp0104_ConstructorKeepsParameter.cs` | 4 | 0 | FP0104 x2, FP0203 x1, FP0302 x1 |
| `Fp0104_ConvertedBranches.cs` | 1 | 0 | FP0104 x1 |
| `Fp0104_EffectRowWrite.cs` | 1 | 0 | FP0104 x1 |
| `Fp0104_ElementHandedOutByCall.cs` | 2 | 0 | FP0104 x2 |
| `Fp0104_MutatingCallOnParameter.cs` | 3 | 0 | FP0104 x3 |
| `Fp0104_NamedTupleSlot.cs` | 1 | 0 | FP0104 x1 |
| `Fp0104_OutArgument.cs` | 6 | 0 | FP0104 x3, FP0201 x1, FP0203 x1, FP0801 x1 |
| `Fp0104_ReferenceInsideValueParameter.cs` | 2 | 0 | FP0104 x1, FP0203 x1 |
| `Fp0104_SpanOverParameter.cs` | 2 | 0 | FP0104 x2 |
| `Fp0104_StructConstructorTakesOverParameter.cs` | 2 | 0 | FP0104 x1, FP0203 x1 |
| `Fp0105_CollectionSubclassChangesItself.cs` | 1 | 0 | FP0105 x1 |
| `Fp0105_DerivedConstructorChangesBaseState.cs` | 2 | 0 | FP0105 x1, FP0203 x1 |
| `Fp0105_EventSubscription.cs` | 2 | 0 | FP0105 x2 |
| `Fp0105_FieldBehindAlias.cs` | 5 | 0 | FP0105 x2, FP0202 x1, FP0203 x2 |
| `Fp0105_FieldKeywordInGetter.cs` | 1 | 0 | FP0105 x1 |
| `Fp0105_LambdaInConstructorRunsLater.cs` | 4 | 0 | FP0105 x2, FP0203 x1, FP0302 x1 |
| `Fp0105_NamedTupleSlot.cs` | 2 | 0 | FP0105 x1, FP0203 x1 |
| `Fp0105_StateHeldInAField.cs` | 6 | 0 | FP0105 x3, FP0203 x3 |
| `Fp0105_StructReplacesItself.cs` | 1 | 0 | FP0105 x1 |
| `Fp0106_FormattingByCulture.cs` | 2 | 0 | FP0106 x2 |
| `Fp0106_QueryOrdersText.cs` | 2 | 0 | FP0106 x2 |
| `Fp0106_SortedCollectionDefaultComparer.cs` | 5 | 0 | FP0106 x4, FP0302 x1 |
| `Fp0106_SortingStringsByCulture.cs` | 1 | 0 | FP0106 x1 |
| `Fp0106_SpanBinarySearch.cs` | 1 | 0 | FP0106 x1 |
| `Fp0106_SpanStringComparer.cs` | 1 | 0 | FP0106 x1 |
| `Fp0107_PointersInCore.cs` | 10 | 0 | FP0107 x10 |
| `Fp0201_PrimaryConstructorParameter.cs` | 2 | 0 | FP0201 x2 |
| `Fp0202_SetAccessor.cs` | 1 | 0 | FP0202 x1 |
| `Fp0203_BuilderInRecord.cs` | 5 | 0 | FP0203 x5 |
| `Fp0203_MutableCollectionInClass.cs` | 2 | 0 | FP0203 x2 |
| `Fp0203_MutableStaticCollection.cs` | 2 | 0 | FP0203 x2 |
| `Fp0203_StaticMemberHandsOutStaticState.cs` | 1 | 0 | FP0203 x1 |
| `Fp0301_DoesNotReturn.cs` | 2 | 0 | FP0301 x2 |
| `Fp0301_ThrowHelper.cs` | 5 | 0 | FP0301 x4, FP0302 x1 |
| `Fp0302_ChangeBetweenTestAndUse.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_ChangeInTheRightSideOfAWrite.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_ChangeThroughFreshLocal.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_CovariantArrayStore.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_DictionaryIndexer.cs` | 5 | 0 | FP0302 x5 |
| `Fp0302_Division.cs` | 2 | 0 | FP0302 x2 |
| `Fp0302_Downcast.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_ElementByPosition.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_EmptySequence.cs` | 2 | 0 | FP0302 x2 |
| `Fp0302_FactsAtTheCall.cs` | 7 | 0 | FP0302 x7 |
| `Fp0302_GuardThatProvesNothing.cs` | 5 | 0 | FP0302 x5 |
| `Fp0302_MethodGroup.cs` | 5 | 0 | FP0102 x2, FP0302 x3 |
| `Fp0302_NegativeArraySize.cs` | 1 | 0 | FP0302 x1 |
| `Fp0302_ParseExactAndConvert.cs` | 3 | 0 | FP0102 x1, FP0302 x2 |
| `Fp0302_PartialCollectionMembers.cs` | 2 | 0 | FP0302 x2 |
| `Fp0302_PartialMathMembers.cs` | 2 | 0 | FP0302 x2 |
| `Fp0302_PartialTextAndRangeMembers.cs` | 3 | 0 | FP0302 x3 |
| `Fp0302_PositionalElementWrite.cs` | 2 | 0 | FP0302 x2 |
| `Fp0302_ScalarConvertOverloads.cs` | 2 | 0 | FP0302 x2 |
| `Fp0302_ThrowingConstructors.cs` | 3 | 0 | FP0102 x1, FP0302 x2 |
| `Fp0303_NullableReturnType.cs` | 4 | 0 | FP0303 x4 |
| `Fp0304_DefaultImmutableArray.cs` | 5 | 0 | FP0304 x5 |
| `Fp0401_OpenClassInCore.cs` | 1 | 1 | CS8509 x1, FP0401 x1 |
| `Fp0403_CaseLeftOpen.cs` | 0 | 1 | FP0403 x1 |
| `Fp0404_ComputedUnionValue.cs` | 0 | 4 | FP0404 x4 |
| `Fp0404_EmptyUnion.cs` | 0 | 3 | FP0404 x3 |
| `Fp0405_FlagTuple.cs` | 1 | 0 | FP0405 x1 |
| `Fp0501_CatchAllBehindCast.cs` | 0 | 1 | FP0501 x1 |
| `Fp0501_CatchAllInTuple.cs` | 0 | 1 | FP0501 x1 |
| `Fp0501_IncompleteClosedHierarchy.cs` | 0 | 1 | FP0501 x1 |
| `Fp0501_NativeUnionCatchAll.cs` | 0 | 1 | FP0501 x1 |
| `Fp0501_NegatedCase.cs` | 0 | 1 | FP0501 x1 |
| `Fp0502_CastHidesCases.cs` | 0 | 1 | FP0502 x1 |
| `Fp0502_MostDerivedConstraint.cs` | 0 | 1 | FP0502 x1 |
| `Fp0502_SwitchStatementMissesCase.cs` | 0 | 1 | FP0502 x1 |
| `Fp0503_IsChain.cs` | 0 | 2 | FP0503 x2 |
| `Fp0601_CastThroughObject.cs` | 3 | 0 | FP0601 x3 |
| `Fp0601_Dynamic.cs` | 1 | 0 | FP0601 x1 |
| `Fp0701_ExtensionReceiver.cs` | 1 | 0 | FP0701 x1 |
| `Fp0801_ConcurrencyPrimitives.cs` | 5 | 0 | FP0801 x5 |
| `Fp0801_CoreCallsNonCoreCode.cs` | 2 | 0 | FP0801 x2 |
| `Fp0801_ImplicitlyTypedShellObject.cs` | 4 | 0 | FP0801 x3, FP0802 x1 |
| `Fp0801_InjectedClock.cs` | 3 | 0 | FP0801 x3 |
| `Fp0801_QueryOverShellExtension.cs` | 1 | 0 | FP0801 x1 |
| `Fp0801_SerializerAndRegex.cs` | 6 | 0 | FP0801 x6 |
| `Fp0801_ShellValueWithoutTypeName.cs` | 6 | 0 | FP0801 x6 |
| `Fp0801_TrustedLibrary.cs` | 1 | 0 | FP0801 x1 |
| `Fp0801_UnnamedShellExtension.cs` | 1 | 0 | FP0801 x1 |
| `Fp0801_UsingStaticShellMember.cs` | 3 | 0 | FP0801 x3 |
| `Fp0802_TasksInCore.cs` | 5 | 0 | FP0802 x5 |
| `Fp0803_ShellTypeDerivesFromCore.cs` | 1 | 0 | FP0803 x1 |
| `Fp0901_GeneratedCodeAttribute.cs` | 1 | 0 | FP0901 x1 |
| `Fp0901_SilencedByPragma.cs` | 2 | 0 | FP0901 x2 |
| `Fp0901_SilencedBySuppressMessage.cs` | 1 | 0 | FP0901 x1 |

## Check on the command line

```sh
python3 demo/count.py             # builds, reads the SARIF logs, compares line by line with the "// expect:" comments
python3 demo/count.py --json      # the same as JSON (errors, warnings, infos per file)
python3 demo/count.py --expected  # only what the comments ask for, without building
```

`count.py` prints one row per file (`E`rrors, `W`arnings, `I`nfos, and the IDs) and ends with
`RESULT: everything as expected` (exit code 0) or lists every line that differs (exit code 1). It also compares the
build's exit code and its `Warning(s)` and `Error(s)` lines with the files: the build exits 1 exactly when a file
holds an error. A finding at another level than its rule's severity in release tracking, and a rule whose category,
default severity or title differs from release tracking, count as a difference too. The heading of each project
splits its errors and warnings by category. The SARIF logs are written to `demo/artifacts/<Project>.sarif`; `count.py` removes the old logs before
it builds.

## Check in the IDE

Open `demo/Demo.slnx` and build once, so that the analyzer project is built and loaded. Each warning and error in
UnhappyPath sits on a line that ends in `// expect: <ID>`; a finding without a location appears in the error list
without a file, and its message names the line that ends in `// expect without location: <ID>`. HappyPath and
KnownGaps show none. Count compiler diagnostics (`CS...`)
and analyzer diagnostics (`FP...`) only: hints and suggestions of the IDE's own inspections are not part of the
numbers above.

Known coverage gaps and their reasons are listed in [FINDINGS.md](FINDINGS.md).
