# Changelog

What each release changes for a project that references the package. The exact definition of every rule is in its
file under [docs/rules](docs/rules).

## 0.22.0

FP0106 reports one wider case (sorting or searching an immutable collection builder of `string` without an explicit
comparer), so a core with such a call fails to build after the update:

* **FP0106** (`Pass the culture or comparer explicitly`): reports `Sort` and `BinarySearch` on
  `ImmutableArray<string>.Builder` and `ImmutableList<string>.Builder` when no comparer is passed or the comparer
  argument is `null` or `Comparer<string>.Default`.
* **FP0503** (`Match union cases in a switch`): stops falsely reporting a nested type pattern inside a property
  subpattern on a union value (`e is { Payload: string text }`), recursing only through binary (`and`/`or`) and
  negated (`not`) patterns.
* **`FPROG_TYPES` (`FprogTypes.cs`)**: `Option<T>(Some<T>)` now normalizes `_isSome` to `some.Value is not null` so
  `new Option<string>(default(Some<string>))` equals `default(Option<string>)` / `new None()` in both `Equals` and
  `GetHashCode`.
* Updated local `reftrace` tool pin to `0.26.1`.

## 0.21.0

No analyzer rule reports wider cases: a build that passed with 0.20.0 passes with 0.21.0.

* **`FPROG_TYPES` (`FprogTypes.cs`)**: added `Fprog.EquatableArray<T>` (and its `[CollectionBuilder]` class
  `Fprog.EquatableArray`), expanding the package-type surface exempted by FP0901 from six to eight types:
  * Element-wise value equality (`IEquatable<EquatableArray<T>>`, `==`, `!=`) and arithmetic `GetHashCode()` from
    element hashes without `System.HashCode`, so positional records holding collections keep value equality without
    hand-written `Equals`/`GetHashCode`.
  * `default(EquatableArray<T>)` is empty (`Empty`, `Length == 0`, `Count == 0`, `IsEmpty == true`) rather than
    throwing `NullReferenceException`.
  * Supports collection expressions (`[]`, `[.. x]`), implicit conversion from `ImmutableArray<T>`, `AsImmutableArray()`,
    `AsSpan()`, zero-allocation `GetEnumerator()`, and `IReadOnlyCollection<T>`/`IEnumerable<T>` (serializes with
    `System.Text.Json` as a JSON array).

## 0.20.0

No rule reports wider cases: a build that passed with 0.19.0 passes with 0.20.0.

* **`FPROG_TYPES` (`FprogTypes.cs`)**: `Fprog.Option<T>` is now a custom `[Union]` readonly struct implementing
  `IUnion` whose `default` value is `None` (no `HasValue`, non-boxing `TryGetValue(out Some<T>)` and
  `TryGetValue(out None)` accessors, and the same `IsSome`, `Or`, `Map`, `Bind` and `OkOr` members).
  * `default(Option<T>)` is a valid `None` rather than an empty union, so `Option<T> = default` works on optional
    constructor parameters, omitted JSON properties and arrays without throwing `SwitchExpressionException`, and
    `None == default` holds in record equality.
  * **FP0404** no longer reports `default(Option<T>)` or `new Option<T>()` (in source or from a referenced assembly);
    `default(Result<T, TError>)` still reports FP0404.
* **FP0103** (`Return every output as part of the result in the functional core`): exempts a custom C# 15 `[Union]`
  type's `public bool TryGetValue(out Case value)` non-boxing pattern-matching accessor (including the underlying
  value type for a nullable value-type case).
* Updated local `reftrace` tool pin to `0.25.1`.

## 0.19.0

No analyzer rule changed: a build that passed with 0.18.0 passes with 0.19.0, and the same uses report.

* **`FPROG_TYPES` (`FprogTypes.cs`)**: added pure instance members on the existing union types without adding new
  types to the six-type surface exempted by FP0901:
  * `Fprog.Option<T>`: `IsSome`, `Or(T fallback)`, `Map<TResult>(Func<T, TResult>)`, `Bind<TResult>(Func<T, Option<TResult>>)`
    and `OkOr<TError>(TError error)`.
  * `Fprog.Result<T, TError>`: `Map<TResult>(Func<T, TResult>)` and `Bind<TResult>(Func<T, Result<TResult, TError>>)`.
* Updated the SDK to `ANcpLua.NET.Sdk` 6.2.28.

## 0.18.0

FP0104, FP0105, FP0106, FP0201, FP0502 and FP0701 report wider cases, so a core with one of the uses below fails
to build after the update:

* **FP0106** (`Pass the culture or comparer explicitly`):
  * Reports any call on a Pure non-culture-free type that passes a null or `default` constant to an `IFormatProvider`
    or `CultureInfo` parameter (`int.Parse(s, null)`, `string.Format(null, "{0}", x)`, `amount.ToString("C", null)`,
    `string.Replace(a, b, ignoreCase: true, culture: null)`), which falls back to `CultureInfo.CurrentCulture`.
  * Reports string compound assignment (`s += amount`) with an `IFormattable` operand outside the culture-free types,
    matching binary string concatenation (`+`).
* **FP0104 / FP0105** (mutation roots): `MutationRoots` follows parenthesized targets, `ref` locals and `ref`
  conditionals when collecting construction assignments, closing alias bypasses.
* **FP0201 / FP0701**: unwrap parenthesized write targets; FP0201 also tracks mutating struct property setters and
  inline-array writes (`IInlineArrayAccessOperation`).
* **FP0502**: a guarded catch-all label (`case var _ when flag:`, `case Shape when flag:`) no longer suppresses missing
  union cases in a `switch` statement.

Also fixed:

* **FP0102**: static `Encoding` properties advise passing an explicit encoding instance.
* Pinned `Microsoft.CodeAnalysis.CSharp` to `5.12.0` to match SDK 11.0.101 and updated the SDK to `ANcpLua.NET.Sdk` 6.2.26.

## 0.17.1

No rule changed: a build that passed with 0.17.0 passes with 0.17.1, and the same uses report. The analyzers are
built with the shared rule set of ANcpLua.NET.Sdk 6.2.10, and the code that set asked to rewrite decides as before.

The page of FP0502 no longer advises against a `switch` statement that names every case and returns from each
section. SDK 11.0.100 compiled it to code that throws `InvalidProgramException` in Release; 11.0.101 fixes that.

## 0.17.0

FP0302 and FP0102 are errors in the core, so a core with one of the uses below fails to build after the update:

* `DateTimeOffset.FromFileTime(long)`: FP0302 now reports every call rather than accepting
  `fileTime >= 0 && fileTime <= 2650467743999999999`. On SDK 11.0.100 in any positive-UTC-offset time zone
  (measured 2026-12-08 in `Europe/Vienna` `+01:00` and `Pacific/Kiritimati` `+14:00`), `2650467743999999999` throws
  `ArgumentException` because adding the local offset exceeds `DateTime.MaxValue`; the safe upper bound depends on the
  local time zone. (FP0102 already reported the row as `hidden(timezone)`.)
* `TimeSpan.Divide(double)` and `TimeSpan / double`: precondition changed from `divisor != 0` to
  `divisor > 0 || divisor < 0`, so FP0302 now reports `double.NaN` (where `NaN != 0` was true while both throw
  `ArgumentException` at runtime on SDK 11.0.100).
* Base constructor calls (`: base(…)` and primary constructor base lists `: Base(…)`): `MemberUses` now resolves their
  locations, so FP0302 and FP0102 report unguarded or hidden calls to base constructors from the member table
  (`Encoding(int)`, `Encoding(int, EncoderFallback, DecoderFallback)`,
  `KeyedCollection<TKey, TItem>(IEqualityComparer<TKey>, int)`, `List<T>(int)` and siblings).

Also fixed:

* FP0302 no longer reports `Uri.HexUnescape(pattern, ref index)` when `index >= 0 && index < pattern.Length` guards the
  call: the call's own `ref` argument no longer invalidates the guard before the call runs (enclosing loops, nested
  mutating arguments and later calls still report).

## 0.16.1

The analyzers are the same as in 0.16.0; a build that passed with 0.16.0 passes with 0.16.1. The README that
nuget.org shows with the package changed: the examples of a silent file and of "No value" are whole files that
compile as printed, with their `using` lines, the `[assembly: Fprog.FunctionalCore]` mark and the class around the
two methods. Before, both were fragments that did not compile when copied.

## 0.16.0

FP0104, FP0105 and FP0102 are errors in the core, so a core with one of the uses below fails to build after the
update. Each `effect` row of the member table now names what the member writes: `effect(this)` for its receiver,
`effect(<parameter>)` for an argument, `effect(global)` for process-wide state (docs/model/purity.md). FP0104 and FP0105
report a write to a receiver or an argument passed by value that is reached from a parameter or a field; FP0102 reports
process-wide state. Before, FP0104 and FP0105 knew a write only by the name list in `Mutators.cs`, and no rule read the
`effect` class (`demo/KnownGaps/Fp0104_EffectWithoutOwner.cs`, now the pairs `Fp0104_EffectRowWrite` and
`Fp0102_ProcessWideStateChange`). They report for the first time, when the receiver or argument named by the row is
reached from a parameter (FP0104) or a field (FP0105), 220 rows (counted 2026-12-05 against the name list of
`Mutators.cs` at `49bb803`):

* `BinaryPrimitives`: `ReverseEndianness` and the 28 `Write…BigEndian` / `Write…LittleEndian` members (`destination`)
* `BitConverter.TryWriteBytes` (13), `BigInteger.TryWriteBytes`, `Decimal.GetBits(decimal, Span<int>)`,
  `IBinaryInteger<T>.WriteBigEndian` / `WriteLittleEndian` (6), `IFloatingPoint<T>.WriteExponent…` /
  `WriteSignificand…` (12), `Vector.Store`, `StoreAligned`, `StoreAlignedNonTemporal` (12)
* `Base64` (9) and `Base64Url` (11) encoders and decoders, `Convert.FromHexString` into a span,
  `Convert.ToBase64CharArray`, `Convert.TryToBase64Chars`
* `Encoding`, `ASCIIEncoding`, `UTF8Encoding`, `UnicodeEncoding`, `UTF32Encoding`, `UTF7Encoding`: `GetBytes`,
  `GetChars`, `TryGetBytes`, `TryGetChars` into an array or span (the output, not the source); `Decoder.GetChars` and
  `Convert`, `Encoder.GetBytes` and `Convert` (the decoder or encoder and the output); `EncodingExtensions.Convert`,
  `GetBytes`, `GetChars` (the writer or output span, and the decoder or encoder of `Convert`); the `Fallback` of
  `DecoderReplacementFallbackBuffer` and `EncoderReplacementFallbackBuffer`; `TextEncoder.Encode` into a `TextWriter`;
  `Rune.EncodeToUtf8` and `EncodeToUtf16`
* `MemoryExtensions.ToLower`, `ToLowerInvariant`, `ToUpper`, `ToUpperInvariant`, `TryWrite` (`destination`);
  `StringNormalizationExtensions.TryNormalize`; `Enum.TryFormat`; `CompareInfo.GetSortKey` into a span
* `CollectionExtensions.InsertRange(List<T>, int, ReadOnlySpan<T>)`, `SortedList.SetByIndex`,
  `DateTimeFormatInfo.SetAllDateTimePatterns`, `Hashtable.GetObjectData`, `BadImageFormatException.GetObjectData`
  (`info`), and `OnDeserialization` of `Dictionary<TKey, TValue>`, `HashSet<T>`, `LinkedList<T>`, `SortedSet<T>` and
  `Hashtable`
* the node argument of `LinkedList<T>.AddFirst`, `AddLast`, `AddBefore`, `AddAfter` and `Remove`;
  `ArraySegment<T>.CopyTo(ArraySegment<T>)` (`destination`); the parser passed to `UriParser.Register`, which sets its
  scheme and port (measured in `MemberTableRuntimeTests.UriParserRegister_Measure`)
* `HashCode.Add` and `AddBytes` on a held `HashCode`; `ArgIterator.GetNextArg`; `UriBuilder.GetHashCode`; the getters
  `Lazy<T>.Value` and `UriBuilder.Uri`, also when their value only fills a tuple; the methods of
  `StringBuilder.AppendInterpolatedStringHandler` called by name, on a handler that holds a builder reached from a
  parameter or a field (a handler counts as a wrapper over the builder it was created with)

FP0102 reports for the first time `Encoding.RegisterProvider` and the three `Type.InvokeMember` overloads (which also
write `target` and `args`). On rows that FP0102 already reported as `hidden(global)`, on `Memory<T>.Pin` and
`ReadOnlyMemory<T>.Pin` (a pinned handle holds the memory in place for the whole process), and on the setters of
`CultureInfo.CurrentCulture`, `CurrentUICulture`, `DefaultThreadCurrentCulture` and `DefaultThreadCurrentUICulture`,
the message now says "process-wide state that it changes" and gives the row's instead.

Further changes to FP0302 and FP0102:

* FP0302 no longer reports a write into a readonly field, or a writable span or memory over it, when the field's
  initializer and its assignments in its own type all create an array of exactly its declared type
  (`private readonly Task[] _tasks;` with `_tasks = new Task[count];` in the constructor). Measured on 2026-12-05 over
  about 1,000 C# files of six repositories with every type in core: the covariant array form reported three writes,
  all into such fields, and none remain. A field of a referenced assembly still reports.
* The instead of `Memory<T>(T[])` no longer suggests `Enumerable.ToArray`, whose array FP0302 reports; it suggests an
  array the member creates, as the other rows do.
* FP0302 reports `Vector<T>.GetHashCode()` and `Vector<T>.ToString()` over an element type that `Vector<T>` does not
  support, such as `decimal` (`vector(T)`; both throw `NotSupportedException`, also inside a `GetHashCode` override,
  where FP0102 excuses the hash).
* FP0102 reports `Uri.TryCreate`, `Uri.IsWellFormedUriString` and `new Uri` over a constant path behind leading
  whitespace (`" /etc/hosts"`), which `Uri` drops before it reads the path.
* FP0302 no longer reports `sbyte.CreateChecked`, `ushort.CreateChecked` and `uint.CreateChecked` where a test keeps the
  value inside the type's range, as for `byte`, `short` and `int`.
* The instead of the generic and of the BFloat16, BigInteger, Decimal32 and Decimal128 `CreateChecked` rows names the
  pairs of number types that no `Create` method converts and the way through `double`; it no longer offers
  `CreateSaturating`, which throws for the same pairs.
* FP0302 reports `double.CreateChecked` from a `Complex<float>` or `Complex<Half>` (new fact `real(TOther)`; it throws
  `OverflowException` for a value with an imaginary part) and `JapaneseCalendar.ToFourDigitYear` past 7981, the last
  year of the current era. It no longer reports the `ReadOnlySpan<T>` and `ReadOnlyMemory<T>` constructors over
  `(array, start, length)` where a test keeps the range inside the array, as for `Span<T>` and `Memory<T>`.

## 0.15.0

FP0302 and FP0102 are errors in the core, so a core with one of the uses below fails to build after the update. They
report for the first time:

* Members, by 94 new rows that candidate signal 6 surfaces for generic Pure types with a static `IsSupported` (all
  measured 2026-12-05 with SDK 11.0.100 in `MemberTableRuntimeTests.VectorSignal6Candidates_Measure`):
  * FP0302 (`partial`, precondition `vector(T)` — 80 rows):
    * `System.Numerics.Vector`: `Add<T>`, `AddSaturate<T>`, `All<T>`, `AllWhereAllBitsSet<T>`, `AndNot<T>`, `Any<T>`,
      `AnyWhereAllBitsSet<T>`, `BitwiseAnd<T>`, `BitwiseOr<T>`, `ClampNative<T>`, `ConcatLowerLower<T>`,
      `ConcatLowerUpper<T>`, `ConcatUpperLower<T>`, `ConcatUpperUpper<T>`, `ConditionalSelect<T>`, `CopySign<T>`,
      `CountWhereAllBitsSet<T>`, `Equals<T>`, `EqualsAll<T>`, `EqualsAny<T>`, `GreaterThan<T>`, `GreaterThanAll<T>`,
      `GreaterThanAny<T>`, `GreaterThanOrEqual<T>`, `GreaterThanOrEqualAll<T>`, `GreaterThanOrEqualAny<T>`,
      `IndexOf<T>`, `IndexOfWhereAllBitsSet<T>`, `IsEvenInteger<T>`, `IsFinite<T>`, `IsInfinity<T>`, `IsInteger<T>`,
      `IsNaN<T>`, `IsNegative<T>`, `IsNegativeInfinity<T>`, `IsNormal<T>`, `IsOddInteger<T>`, `IsPositive<T>`,
      `IsPositiveInfinity<T>`, `IsSubnormal<T>`, `IsZero<T>`, `LastIndexOf<T>`, `LastIndexOfWhereAllBitsSet<T>`,
      `LessThan<T>`, `LessThanAll<T>`, `LessThanAny<T>`, `LessThanOrEqual<T>`, `LessThanOrEqualAll<T>`,
      `LessThanOrEqualAny<T>`, `Max<T>`, `MaxMagnitude<T>`, `MaxMagnitudeNumber<T>`, `MaxNative<T>`, `MaxNumber<T>`,
      `Min<T>`, `MinMagnitude<T>`, `MinMagnitudeNumber<T>`, `MinNative<T>`, `MinNumber<T>`,
      `Multiply<T>(Vector<T>, Vector<T>)`, `Multiply<T>(Vector<T>, T)`, `Multiply<T>(T, Vector<T>)`, `Negate<T>`,
      `None<T>`, `NoneWhereAllBitsSet<T>`, `OnesComplement<T>`, `Reverse<T>`, `SquareRoot<T>`, `Subtract<T>`,
      `SubtractSaturate<T>`, `Unzip<T>`, `UnzipEven<T>`, `UnzipOdd<T>`, `Xor<T>`, `Zip<T>`, `ZipLower<T>`, `ZipUpper<T>`
    * `System.Numerics.Vector<T>`: `op_LeftShift`, `op_RightShift`, `op_UnsignedRightShift`
  * FP0302 + FP0102 (`partial,hidden(platform)` — 14 rows; depend on machine SIMD width):
    * `vector(T)`: `Vector.CreateAlternatingSequence<T>`, `Vector.CreateGeometricSequence<T>`,
      `Vector.CreateSequence<T>`, and the 10 C# 14 extension properties (`Vector<T>.E`, `Epsilon`, `NaN`,
      `NegativeInfinity`, `NegativeOne`, `NegativeZero`, `Pi`, `PositiveInfinity`, `SignSequence`, `Tau`, resolved to
      `Vector.get_*<T>` via `AssociatedExtensionImplementation`)
    * `floating(T)`: `Vector.CreateHarmonicSequence<T>` (also throws `DivideByZeroException` on integral zero lane
      denominators, including unsigned wrap-around such as `byte` `(255, 1)`)

* Members, by existing rows of the member table updated from `total` or `effect` to `partial` with `vector(T)` (all 24
  measured to throw `NotSupportedException` for unsupported element types such as `decimal` or `char` on 2026-12-05
  with SDK 11.0.100 in `MemberTableRuntimeTests.LegacyAfter014_Measure`):
  * `System.Numerics.Vector`: `Abs<T>(Vector<T>)`, `Clamp<T>(Vector<T>, Vector<T>, Vector<T>)`,
    `Count<T>(Vector<T>, T)`, `Dot<T>(Vector<T>, Vector<T>)`, `Sum<T>(Vector<T>)`, `ToScalar<T>(Vector<T>)`,
    `StoreUnsafe<T>(Vector<T>, ref T)`, `StoreUnsafe<T>(Vector<T>, ref T, nuint)`
  * `System.Numerics.Vector<T>`: `Equals(Vector<T>)`, `Equals(object)`, `TryCopyTo(Span<T>)`,
    `op_Addition`, `op_BitwiseAnd`, `op_BitwiseOr`, `op_Equality`, `op_ExclusiveOr`, `op_Inequality`,
    `op_Multiply(Vector<T>, Vector<T>)`, `op_Multiply(Vector<T>, T)`, `op_Multiply(T, Vector<T>)`,
    `op_OnesComplement`, `op_Subtraction`, `op_UnaryNegation`, `op_UnaryPlus`
* Forms:
  * a conditional ref store of `null` or `default` into a covariant array element,
    `(flag ? ref slots[0] : ref fallback) = null` (also `??= null` and in a tuple deconstruction), which lowers to
    `ldelema` and throws `ArrayTypeMismatchException` at run time even when storing `null`
  * a target-typed user-defined or `dynamic` element conversion inside a tuple-literal deconstruction, as in
    `(slots[0], _) = (box, 1)` or `(slots[0], x) = (1, box)`
  * a nested or wrapped user-defined or `dynamic` conversion inside a stored value or compound operand (boxing,
    numeric/reference widening, nullable wrapping, a System outer conversion such as `BigInteger` over an inner user
    conversion, or inside a conditional branch; standalone conversions outside a store stay governed by their own
    rules, like ordinary calls)
  * implicit string concatenation (`+=`, `= "a" + x`, `+= "a" + x`) or string interpolation (`= $"{x}"`) inside a
    positional element store when an operand is not proved free of user `ToString()` (or user `IFormattable` /
    `ISpanFormattable` / `IUtf8SpanFormattable` for interpolation). Enums, `T : Enum`, arrays, delegates, built-in
    primitives, sealed classes and structs without a `ToString()` override, source `record struct` and `sealed record`
    types with synthesized `ToString()` over positional or automatic properties (`{ get; init; }`) and public fields of safe types, listed pure `System` types
    (`StringBuilder`, `Complex`, `Range`, `Index`, `Guid`, `DateTime`, `BigInteger`, `Span<T>` / `Memory<T>`, etc.),
    and `Nullable<T>`, tuples and `KeyValuePair<TKey, TValue>` of safe types stay silent; unsealed types (such as
    `object` or `Uri`), explicit user `ToString()` overrides and other `System` overrides report
  * a precondition-guarded setter whose precondition reads `n` when the right side mutates the collection or reassigns
    a value-type receiver, as in `seg[0] = Reset(ref seg)` on `ArraySegment<T>`
  * `ArraySegment<T>[^1]` (`System.Index` implicit-indexer reads and writes on `ArraySegment<T>`, including covariant
    writes and right-hand-side resets)
  * `decimal` precondition guards whose path condition or `for`-loop initializer leaves a fractional or open-interval
    bad state (such as `d > -0.5m ? Math.Clamp(1m, 0m, d) : 0m`, `d > 0m ? Math.Clamp(1m, 1m, d) : 0m`,
    `for (decimal d = -0.5m; …) Math.Clamp(1m, 0m, d)`, `d == 0.5m ? Math.Clamp(1m, 2m, d) : 0m`,
    `d > 0m && d < 1m ? Math.Clamp(1m, 2m, d) : 0m`, or `Convert.ToByte(d)` guarded by `d >= -0.6m` or `d <= 255.5m`;
    measured 2026-12-05 with SDK 11.0.100 in `MemberTableRuntimeTests.DecimalBounds_Measure`). Difference bounds now
    round to integers only when both variables are integral; bounds touching a `decimal` or `decimal?` variable keep
    their exact `decimal` value and strictness (`<` vs `<=`), and drop sums that would lose 96-bit `decimal` precision.

Fixed in the same release:

* FP0302 no longer reports a `decimal` division by a value with a fractional offset that a test keeps away from zero,
  as `parts > 1m ? amount / (parts - 0.5m) : 0m`: the exact `decimal` bounds read it, so the former rule that left such
  a divisor unproved is gone, and so is the rule that a local holding `Length` or `Count` plus a fractional constant
  had no bound.
* FP0302 no longer reports a covariant array write when the element type parameter reaches an `Enum` or value-type
  constraint transitively (`where T : U where U : Enum`), when storing `default(Nullable<T>)` (such as
  `default(int?)`) into a reference-type array, `ArraySegment<T>` or `Array.Fill`, or when storing `default!` into a
  generic `ArraySegment<T>` indexer (`nullvalue(value)` now reads `IPropertySymbol.Type`).
* FP0102 no longer reports untyped `Sort` and `BinarySearch` overloads with `Comparer<NFloat>.Default`, which orders by
  value (`culturefree`).

## 0.14.0

FP0302 is an error in the core, so a core with one of the uses below fails to build after the update. It reports for
the first time:

* Members, by new rows of the member table:
  * `System.Array.Fill<T>(T[], T)` and `Array.Fill<T>(T[], T, int, int)`: `exact(array)`, a null `value`
    (`nullvalue(value)`) or nothing to fill (an empty array, a `count` of 0), and the second also a `startIndex` and
    `count` inside the array. An array of a derived element type throws `ArrayTypeMismatchException` for a value of
    another type, and null or an empty fill throws nothing (measured 2026-12-05 with SDK 11.0.100).
  * `System.MemoryExtensions.AsMemory(string, Range)`, at every use, as `AsSpan(string, Range)` already did.
  * `System.MemoryExtensions.AsSpan<T>(ArraySegment<T>)`, `AsMemory<T>(ArraySegment<T>)`,
    `Span<T>.op_Implicit(ArraySegment<T>)` and `Memory<T>.op_Implicit(ArraySegment<T>)` (`exact(segment)`), and
    `System.MemoryExtensions.AsSpan<T>(ArraySegment<T>, Range)` at every use. Every writable span or memory over an
    `ArraySegment<T>` backed by an array of a derived element type throws `ArrayTypeMismatchException`, even at
    length 0 (measured 2026-12-05 with SDK 11.0.100).
* Uses of rows that reported fewer before:
  * `ArraySegment<T>`'s indexer setter now also takes `exact(this)`: a store into a segment over an array of a
    derived element type throws `ArrayTypeMismatchException`. A segment of a value type, a sealed class, or `Enum`, or
    one built in place or in a single-assignment unaliased local from `default`, `new ArraySegment<T>()`,
    `ArraySegment<T>.Empty` or an exact array, stays silent.
  * `Vector.Divide<T>(Vector<T>, T)` and `Vector<T>.op_Division(Vector<T>, T)` take the new fact `vector(T)`: an
    element type that `Vector<T>` does not support, such as `decimal` or `char`, throws `NotSupportedException`.
* Forms:
  * a positional read or write of a `StringBuilder`, also `sb[^1]`, which now runs through the positional form with
    its guards; `sb[^1]` was not checked at all, and a write whose right side changes the builder now reports
  * a write into an array element through a conditional ref expression, `(flag ? ref slots[0] : ref other) = value`,
    or as a `ref` or `out` argument of a dynamic call, where the array admits a derived element type
  * a write through a conditional ref expression or a dynamic `ref`/`out` argument to a local whose size or creation
    a guard relied on, as in `(flag ? ref n : ref m) = -1; return new int[n];`
  * a positional write whose store runs user code after the access: a user-defined or dynamic operator of `op=`,
    `++` or `--`, a user-defined conversion or one from `dynamic`, or a `Deconstruct` method
  * a later target of a deconstruction into a collection with a virtual or eventing setter, as `items[1]` in
    `(items[0], items[1]) = (1, 2)` on an `ObservableCollection<int>`; `docs/BOUNDARIES.md` recommended this form
    before and no longer does
  * a later positional use after `slots[0] = value` where `value` converts by user code or from `dynamic`

Fixed in the same release:

* FP0302 no longer reports a deconstruction from a positional record whose `Deconstruct` and getters the compiler
  writes, as `(list[0], list[1]) = point` for `readonly record struct Point(int X, int Y)` under `list.Count >= 2`:
  they read the record's backing fields. A positional property with a getter of its own still runs user code and
  reports (N1 of the 0.14.0 review).
* FP0302 no longer reports a store of null through `ArraySegment<T>` (`segment[0] = null`) or `Array.Fill(slots, null)`,
  which pass every array, nor `Array.Fill` with nothing to fill: the new fact `nullvalue(p)` holds for the null constant
  or `default` of the parameter's own type ([The member table](docs/model/purity.md#the-member-table)); a boxed
  `default(int)` is a value and still reports (N2 and N3 of the 0.14.0 review).

* FP0302 reads a local that holds `c.Length` or `c.Count` plus a fractional constant, as in
  `decimal max = values.Length - 0.5m`, as unknown. 0.13.0 rounded the bound up to `max >= 0`, so
  `Math.Clamp(0m, 0m, max)` stayed silent, which throws `ArgumentException` for an empty array; it reports again, as in
  0.12.0.
* FP0302 no longer reports a covariant write or `exact(array)` for an array created in place
  (`new object[2].AsSpan()`, `Span<object> view = new object[2];`), for the `null` constant
  (`((object[]?)null).AsSpan()`), for a store of the `null` constant or of `default` of the element type through `=`,
  `??=` or a deconstruction from a tuple literal, or for a type parameter constrained to `Enum`. A `default(int)` boxed
  into an `object[]` is a value and still reports.
* FP0302 reads an operator, conversion or `Deconstruct` that a System type declares as running no user code, so
  `list[i] += span` over `List<TimeSpan>`, `list[i] = 5` over `List<BigInteger>` and `(list[0], list[1]) = entry` for a
  `KeyValuePair` keep their guard, and so does a deconstruction of a tuple value such as `(list[0], list[1]) = pair`.
  An abstract or virtual operator of a generic math interface, as `list[0] += T.One` for `T : INumber<T>`, runs the
  type argument's operator and reports; so does a compound operand that converts by user code, as `items[0] += box`
  where `box` converts to `int` through its own operator.
* FP0302 now guards `MemoryExtensions.AsSpan<T>(ArraySegment<T>, int)`, `AsSpan<T>(ArraySegment<T>, int, int)`,
  `AsMemory<T>(ArraySegment<T>, int)` and `AsMemory<T>(ArraySegment<T>, int, int)` with `exact(segment)` and their
  `int` bounds (all four return empty without throwing on `default(ArraySegment<T>)`), and the `instead` texts on the
  `ArraySegment<T>` and `MemoryExtensions` `ArraySegment<T>` rows recommend forms that silence FP0302.
* FP0102 no longer reports the untyped `Sort` and `BinarySearch` overloads with `Comparer<T>.Default` of `BFloat16`,
  `Decimal32`, `Decimal64` or `Decimal128`, which order by value (`culturefree`).

## 0.13.0

FP0302 and FP0102 are errors in the core, so a core with one of the uses below fails to build after the update. They
report for the first time:

* Members, by new rows of the member table:
  * FP0302: `System.Linq.ImmutableArrayExtensions.ToDictionary`, four overloads (below)
  * FP0302: `System.MemoryExtensions.AsSpan<T>(T[])`, `AsMemory<T>(T[])`, `AsSpan<T>(T[], Range)` and
    `AsMemory<T>(T[], Range)`, and the conversions `Span<T>.op_Implicit(T[])`, also as the span conversion of C# 14
    (`Span<object> view = values;`), and `Memory<T>.op_Implicit(T[])` (below)
* Forms:
  * FP0302: `new T[size]` with a size that can be negative
  * FP0302: a positional write whose right side can change the size of the collection it writes into
  * FP0302: a write into an element of an array that an array of a derived element type can stand in for
  * FP0302: a positional use after a dynamic compound assignment, `++` or `--` of an element under a size test

* FP0302 reports `ImmutableArray<T>.ToDictionary(...)` with a key that can repeat, as it reports
  `Enumerable.ToDictionary`: each overload throws `ArgumentException` on a repeated key (measured 2026-12-05 with SDK
  11.0.100), and a source of pairwise distinct constant keys written in place stays silent (`distinct(...)`). The
  member table gains rows for these newly reported members:
  * `System.Linq.ImmutableArrayExtensions.ToDictionary<TKey, T>(ImmutableArray<T>, Func<T, TKey>)`
  * `System.Linq.ImmutableArrayExtensions.ToDictionary<TKey, T>(ImmutableArray<T>, Func<T, TKey>, IEqualityComparer<TKey>)`
  * `System.Linq.ImmutableArrayExtensions.ToDictionary<TKey, TElement, T>(ImmutableArray<T>, Func<T, TKey>, Func<T, TElement>)`
  * `System.Linq.ImmutableArrayExtensions.ToDictionary<TKey, TElement, T>(ImmutableArray<T>, Func<T, TKey>, Func<T, TElement>, IEqualityComparer<TKey>)`

  The reference pack documents these overloads without an exception, so `scripts/member_candidates.py` had no signal
  for them. Signal 5 now makes a static mirror of a signalled `Enumerable` member a candidate
  ([The member table](docs/model/purity.md#the-member-table)).
* FP0302 reports an array creation `new T[size]` whose size can be negative, which throws `OverflowException`
  (measured 2026-12-05 with SDK 11.0.100), unless a test or a known fact excludes it: a constant, a `Length` or
  `Count` plus a constant, an unsigned size, a local that holds such a size from its initializer, a sum of these such
  as `first.Length + second.Count`, or a test such as `size >= 0` ([Array sizes](docs/rules/FP0302.md#array-sizes)).
  `new int[size]` over an `int` parameter, `new int[values.Length - 1]` and `new int[size * 2]` now report.
* FP0302 reports a positional write whose right side can change the size of the collection it writes into. A setter
  checks its index when it runs, after the right side of `=`, `op=` and `??=` and after the whole right side of a
  deconstruction, while `list[^1]` takes the size at the access (measured 2026-12-05 with SDK 11.0.100: each threw
  `ArgumentOutOfRangeException` after the right side removed an element). 0.12.0 ended the guard's reach at the
  element access, so `if (list.Count > 0) list[0] = list.Remove(x) ? 1 : 0;`, the same with `??=`, `+=`,
  `list[^1] = …` or `list[list.Count - 1] = …`, and `(list[0], list[1]) = (a, list.Remove(x) ? b : c)` stayed silent
  and now report. A right side that only reads, writes an element, or changes a fresh local or another array stays
  silent. FP0302 is an error in the core, so a core with such a write fails to build after the update: change the
  collection before the size test or after the write.
* FP0302 reports a write into an element of an array that an array of a derived element type can stand in for: an
  array of a class that is not sealed (`object[]` among them), of an interface, of such arrays, or of a type parameter
  without a `struct` or `unmanaged` constraint. The runtime checks such a write against the type the array was created
  with and throws `ArrayTypeMismatchException` for a value of another type, with the index in range (measured
  2026-12-05 with SDK 11.0.100 for `=`, `??=`, a deconstruction, a `ref` or `out` argument, a `ref` local and a `ref`
  return; [Covariant arrays](docs/rules/FP0302.md#covariant-arrays)). The write reports unless the stored value is the
  `null` constant or the array is a local that holds, from its initializer, an array it creates with its own type
  (`new object[n]`, an array initializer, a collection expression) with exactly the type it is written as; a cast in
  between, as in `((object[])names)[0] = value` over `var names = new string[1];`, keeps the created type and reports.
  So `slots[0] = value` on an `object[]` parameter and after `var copy = values.ToArray();` now report, while `object[] copy = [.. values];` and arrays of `string`, of
  value types and of sealed classes stay silent. FP0302 is an error in the core, so a core with such a write fails to
  build after the update: create the array in the member or build an `ImmutableArray<T>`.
* FP0302 no longer reports division of `Vector<float>` and `Vector<double>`, which gives infinities or NaN for a zero
  divisor and throws nothing (measured 2026-12-05 with SDK 11.0.100; `Vector<int>` throws `DivideByZeroException`). The
  new fact `floating(T)` holds for a `float` or `double` type argument
  ([The member table](docs/model/purity.md#the-member-table)), and four rows use it:
  * `System.Numerics.Vector.Divide<T>(Vector<T>, Vector<T>)` and `Vector<T>.op_Division(Vector<T>, Vector<T>)`:
    `floating(T)`, so an integer element type still reports at every use
  * `System.Numerics.Vector.Divide<T>(Vector<T>, T)` and `Vector<T>.op_Division(Vector<T>, T)`:
    `floating(T) || right != 0`
* FP0302 ends a size test at a dynamic compound assignment, `++` or `--` of an element, as at a user-defined compound
  operator: the operator is bound at run time, and a user-defined one can change the list (measured 2026-12-05 with
  SDK 11.0.100). 0.12.0 kept `if (slots.Count >= 2) { slots[0] += 1; return slots[1]; }` over a `List<dynamic>`
  silent; it now reports `slots[1]`. A plain `=` into a `List<dynamic>` keeps the test.
* FP0302 decides the exact runtime type of an array for the members that make a writable `Span<T>` or `Memory<T>`
  over it, which throw `ArrayTypeMismatchException` for an array of a derived element type and nothing for
  `ReadOnlySpan<T>` or `ReadOnlyMemory<T>` (measured 2026-12-05 with SDK 11.0.100,
  [Covariant arrays](docs/rules/FP0302.md#covariant-arrays)). The new fact `exact(array)` holds when the parameter's
  element type admits no derived array (a value type, a sealed class, `Enum`) or the argument is a local created with
  exactly that type ([The member table](docs/model/purity.md#the-member-table)).
  * Fewer uses report: `new Span<T>(array)`, `new Memory<T>(array)` and their `(array, start, length)` overloads, and
    `AsSpan`/`AsMemory` with `start` or `start, length`, now take `exact(array)` and, where they take them, a start and
    length that a constant or a test keeps inside the array. `new Span<int>(numbers)`, `names.AsSpan()` over a
    `string[]` and `new Span<int>(numbers, 0, numbers.Length)` stay silent.
  * Uses that report for the first time: the six members listed above, which had no row. `AsSpan<T>(T[])`,
    `AsMemory<T>(T[])` and the two conversions take `exact(array)`; the two `Range` overloads report at every use,
    as the `Index` overloads already did. `Span<object> view = values;` and `values.AsSpan()` over an `object[]`
    parameter now report.
* FP0102 no longer reports the ten untyped `Array` and `ArrayList` `Sort` and `BinarySearch` overloads that take an
  `IComparer` when the comparer is `Comparer<T>.Default` of a type whose default order reads no culture, such as
  `Array.Sort(values, Comparer<int>.Default)`: their hidden-unless became `comparer(comparer) || culturefree(comparer)`
  ([The member table](docs/model/purity.md#the-member-table)). `Comparer<string>.Default`, `Comparer<object>.Default`,
  a tuple holding a `string` and a type parameter still report (measured 2026-12-05 with SDK 11.0.100:
  `Comparer<string>.Default` ordered "ä" and "z" one way under de-DE and the other under sv-SE).
* FP0302 knows that a local assigned once, by its initializer, from `c.Length` or `c.Count` plus a constant `k` is at
  least `k`, so `var count = list.Count;` guards `new int[count]`, and a division by `count + 1`, also after the list
  changes.
* FP0302's message for `AsSpan<T>(T[], Index)`, `AsSpan<T>(T[], Range)`, `AsMemory<T>(T[], Index)` and
  `AsMemory<T>(T[], Range)`, which report at every use, now names `AsSpan(start)`, `AsSpan(start, length)`,
  `AsMemory(start)` or `AsMemory(start, length)` after a test of the bounds, which stays silent on an array of exactly
  `T[]`. The old text named the test alone, which leaves these overloads reported.

## 0.12.0

* FP0302 keeps a prior `Count`/`Length` guard on a concrete direct-size collection (`List<T>`,
  `ImmutableArray<T>.Builder`, `ImmutableList<T>.Builder`, `BitArray`, `StringCollection`, `StringBuilder`) across
  plain positional element writes (`=`, `??=`, built-in compound assignment without a user-defined conversion,
  built-in `++`/`--`, deconstruction of a tuple literal at every nested level) to arrays, `Span<T>` and those six
  collections, so `if (list.Count >= 2) { list[0] = a; list[1] = b; }` and in-place loops stay silent. Virtual or
  eventing setters (`Collection<T>`, `ObservableCollection<T>`, `KeyedCollection<TKey, TItem>`, `ArrayList`),
  interfaces (`IList<T>`, `IList`, `IReadOnlyList<T>`), `OrderedDictionary`, shadowed subclass indexers or
  `Count`/`Length` (reached through `^`), keyed indexers, user-defined compound operators or conversions, a value
  taken apart by its `Deconstruct` method, `ref`/`out` element arguments, mutating right-hand-side calls and dynamic
  getters still invalidate the guard.
* FP0302 no longer reports `ImmutableDictionary.ToImmutableDictionary` or
  `ImmutableSortedDictionary.ToImmutableSortedDictionary` when a repeated key can only bring an equal value
  (`samevalue(...)`, measured 2026-12-04 with SDK 11.0.100: both collections throw `ArgumentException` on a repeated key
  only when `valueComparer.Equals(existing, value)` is `false`). Calls such as
  `names.ToImmutableDictionary(static name => name, static name => name.Length)`, `names.ToImmutableDictionary(static name => name)`,
  constant or `default`/`null` element selectors with a known reflexive value comparer, and sorted lookups with
  `StringComparer.Ordinal` stay silent. Calls with distinct members per key, non-canonical key types (`decimal` `1.0m`
  vs `1.00m`, floating-point `-0.0` vs `0.0`, `DateTime.Kind`, `DateTimeOffset.Offset`), narrowing key conversions,
  `StringComparer.OrdinalIgnoreCase` without a matching value comparer, culture-ordered sorted text keys, custom or
  non-reflexive value types/comparers, `Enumerable.ToDictionary` and `FrozenDictionary.ToFrozenDictionary` still report.
* FP0102 reports all four `Uri.TryCreate` overloads (`(string, UriKind, out Uri)` and
  `(string, in UriCreationOptions, out Uri)` for `platform` and `global`, and `(Uri, string, out Uri)` and
  `(Uri, Uri, out Uri)` for `global`), `Uri.IsWellFormedUriString(string, UriKind)` (for `platform` and `global`), and
  `new CaseInsensitiveComparer()` and `CaseInsensitiveComparer.Default` (for `culture`; measured 2026-12-04 on osx-arm64
  with SDK 11.0.100: `"/etc/hosts"`, `"C:\temp\a.txt"` and `"\\server\share"` produce `file:` URIs, `UriParser.Register`
  changes parsing on all four `TryCreate` overloads—including constant relative paths and parsed relative `Uri` values
  against a base `Uri`—and on `IsWellFormedUriString`, and `CaseInsensitiveComparer` compares `"i"` against `"I"` by the
  current culture while `CaseInsensitiveComparer.DefaultInvariant` does not). Constant ASCII addresses without a leading
  slash or backslash that use a built-in non-file scheme (`http`, `https`, `ws`, `wss`, `ftp`, `mailto`) or a constant
  relative path stay silent via `address(...)` on the two string-only `Uri.TryCreate` overloads and
  `Uri.IsWellFormedUriString`; the two base-`Uri` overloads of `Uri.TryCreate` report at every use, and so does
  `new Uri(baseUri, relativeUri)` over two `Uri` values, which resolves the same way (measured the same day). Existing `instead`
  messages on `Uri`, `UriBuilder` and `UriTypeConverter` now direct string parsing and base-URI resolution to the shell
  instead of recommending `Uri.TryCreate` inside the core. FP0102 is an error in the core, so a core parsing or
  resolving URIs or using `CaseInsensitiveComparer` with the current culture fails to build after the update (3,748
  member-table rows).
* The member table took 53 rows from the Mac measurement of the 518 platform-, zone-, culture- and ICU-dependent rows
  (1 added, 52 updated; 3,741 rows in total; measured 2026-12-04 with SDK 11.0.100 on osx-arm64 against the linux-x64
  audit, [docs/BOUNDARIES.md](docs/BOUNDARIES.md)). FP0102 is an error in the core, so a core with one of the newly
  reported uses fails to build after the update.
  - FP0102 reports for the first time:
    - `Comparer.Default`, which compares text with the culture that was current when the process first used it.
    - `Array` and `ArrayList`: `Sort` and `BinarySearch` (18 untyped overloads) without an explicit ordering comparer
      or with `null`; the 10 overloads taking `IComparer` stay silent under `comparer(comparer)` when a comparer such
      as `StringComparer.Ordinal`, `Comparer.DefaultInvariant` or `new Comparer(culture)` is passed. FP0302 reported
      the untyped calls already.
    - `string` and `StringNormalizationExtensions`: `Normalize`, `IsNormalized`, `GetNormalizedLength` and
      `TryNormalize` (11 overloads), which follow the Unicode/ICU data of the machine (`\U00016D68` stayed unsplit
      under `FormD` on linux-x64 ICU 74.2 and decomposed to `U+16D67 U+16D67` on osx-arm64). FP0302 reported them
      already.
  - The message changed on 23 `Vector` and `Vector<T>` rows (19 that previously named `Vector128`, a Shell type under
    `System.Runtime.Intrinsics` that FP0801 reports in the core, and 4—`CreateScalarUnsafe`,
    `Vector<T>.CopyTo(Span<byte>)`, `TryCopyTo(Span<byte>)` and the indexer—that previously named `Vector.CreateScalar`,
    the `Vector<T>` indexer or `Vector<T>.Count`): they now direct callers to loop over a span, take the `Vector<T>`
    from the shell, or use `BinaryPrimitives` when writing bytes.
* FP0302 reports a positional element write as it reports the read: `slots[0] = value`, a deconstruction into
  `slots[0]` and `out slots[0]` as an argument, on an array, a `Span<T>` or a System collection whose `int` indexer
  has a setter (`List<T>`, `IList<T>`, `Collection<T>`, `ArrayList`, `BitArray`, the builders of `ImmutableArray<T>`
  and `ImmutableList<T>`), where no test keeps the index inside the collection. Each throws for an empty collection,
  the `out` argument before the call runs (measured 2026-12-04 with SDK 11.0.100), and passed before; `+=`, `++`, `--`
  and a `ref` argument already reported. FP0302 is an error in the core, so a core with such a write fails to build
  after the update: test the index against `Length` or `Count` first, or guard the write with a list pattern, as in
  `if (slots is [_, ..]) slots[0] = value;`, and return the failure as `Fprog.Option<T>` for the other case. A write
  to a dictionary indexer adds or replaces and stays silent. An array that a local holds from its creation has the
  size the creation states, so `var pair = new int[2]; pair[0] = x; pair[1] = y;` and a `for` loop up to
  `values.Length` that fills `new int[values.Length]` stay silent, and so does a read such as `pair[0]`, which
  reported before. `BitVector32`, whose `int` indexer takes a bit mask and cannot fail, no longer reports.
* FP0901 reports the marks of generated code that take a declaration carrying `[Fprog.FunctionalCore]` out of every
  rule: `[GeneratedCode]` on that declaration, on a member or nested type inside it, on a type around it or on the
  assembly or the module, and the `<auto-generated>` header comment or the generated file name (such as `*.g.cs` or
  `*.designer.cs`) of a file that holds one. A core type under such a mark no longer builds after the update: remove
  the mark, or, for a file a tool writes, set `generated_code = true` for it in `.editorconfig`. FP0901 still reports
  nothing in a file that `generated_code = true` marks, in the package's `FprogTypes.cs`, in source generators'
  output, whose generated part does not carry `[Fprog.FunctionalCore]`, and for a `[GeneratedCode]` that takes nothing
  out, as on a type with several partial parts.
* FP0302's message for the `Encoding` members that an encoding with an exception fallback can fail (`GetString`,
  `GetBytes`, `GetChars`, their counts and `Try` forms, the `EncodingExtensions` sequence forms and `Encoding.Convert`)
  now leads with validating the input, as `Utf8.IsValid` does for bytes, `Utf16.IsValid` for text and `Ascii.IsValid`
  for ASCII, and returning the failure; a static encoding such as `Encoding.UTF8` stays the way for code that wants the
  replacement character. With the old text 0 of 5 agents fixed the demo case as its twin does, with the new one 5 of 5
  (docs/EVAL.md, "Ten pairs").
* The member table took 161 corrected rows from a check of all 3,740 rows against the runtime (measured 2026-12-04
  with SDK 11.0.100 on linux-x64 and again on osx-arm64; [docs/BOUNDARIES.md](docs/BOUNDARIES.md)). FP0302 and FP0102
  are errors in the core, so a core with one of the uses listed below fails to build after the update. Fewer uses
  report where a row gained its precondition: an index and a count that a constant or a test keeps inside the
  collection (`Array.IndexOf(values, value, 0, values.Length)`, `text.ToCharArray(0, 3)` under `text.Length >= 3`, and
  the like on `List<T>`, `ImmutableArray<T>`, `ImmutableList<T>`, `string`, `StringBuilder` and `Convert`), a constant
  `CompareOptions`, `DateTimeStyles`, `StringComparison` or `Base64FormattingOptions` that the member accepts,
  `NumberStyles.HexFloat` for `double.TryParse` and `Half.TryParse`, a tested range before `short.CreateChecked` and
  `int.CreateChecked`, a divisor other than zero for `Vector.Divide` and `Vector<T> / T`, `Version.ToString(2)`, and
  the `IBufferWriter` forms of `EncodingExtensions.GetBytes` and `GetChars` on a static encoding such as
  `Encoding.UTF8`.
  - FP0302 reports for the first time:
    - `Enumerable`: `Order`, `OrderDescending`, `OrderBy`, `OrderByDescending`, `ThenBy` and `ThenByDescending`, as a
      call, an `orderby` key or a method group, when the keys have no `IComparable` and no comparer orders them, since
      enumerating the result throws. Keys such as `int`, `string`, `DateTime`, an enum or a tuple of these stay silent.
    - `MemoryExtensions`: `BinarySearch(value, comparer)` of a `Span<T>` or a `ReadOnlySpan<T>` with
      `Comparer<T>.Default` over such a type.
    - `GregorianCalendar`, `JulianCalendar`, `KoreanCalendar`, `ThaiBuddhistCalendar`: `ToFourDigitYear` with a year
      that no constant and no test keeps inside the calendar's years (0..9999 for the first two, 0..99 or 2334..12332,
      0..99 or 544..10542).
    - `ReadOnlyMemory<T>`: `Pin`, which throws for an element type that holds references. FP0102 reported it already.
  - FP0102 reports for the first time: `new Uri(baseUri, relativeUri)` over a `string`, also with `dontEscape`. The
    text can be an address of its own whose scheme has a registered parser. FP0302 reported it already.
  - FP0302 reports in more cases:
    - `GregorianCalendar`, `JulianCalendar`, `KoreanCalendar`, `ThaiBuddhistCalendar`, `HijriCalendar`,
      `PersianCalendar`, `TaiwanCalendar`: `GetDaysInMonth`, `GetDaysInYear`, `GetMonthsInYear`, `IsLeapMonth` and
      `IsLeapYear` with an era, `GetLeapMonth` of the first, fifth and sixth, and `ToFourDigitYear` of the last three.
      The year now has to stay inside the calendar's years as well (1..9999, 1..9999, 2334..12332, 544..10542, 1..9666,
      1..9378, 1..8088; `ToFourDigitYear` from 0, of `TaiwanCalendar` from 1), and the month inside the months of the
      last Hijri and Persian year.
    - `ArrayList`: `IndexOf(value, startIndex)`, at every use, since an `ArrayList` can wrap an array that is no vector.
    - `Span<T>`, `ReadOnlySpan<T>`: `new Span<T>(pointer, length)`, at every use, since it throws for a `T` that holds
      references. FP0107 reports the pointer already.
  - The message changed where it named a way out that fails or hides a failure: `string.Normalize` and `IsNormalized`
    name U+FFFE next to lone surrogates, `Base64.DecodeFromChars` and `DecodeFromUtf8` name `Base64.IsValid`,
    `string.Join(separator, value, startIndex, count)` names a test of the range ahead of `Skip` and `Take`, `IFloatingPoint<T>.Round` drops the limits of 15 and 6 digits that `double` and `float` do not
    have, and `Decimal64.CreateChecked` no longer names `CreateSaturating`, which drops the imaginary part of a
    `Complex`.

## 0.11.0

* FP0302 now bounds a found ordinal `IndexOf` or `LastIndexOf` of a `string` or span with a constant non-empty text
  needle of length `L` by `n - L`, so FP0302 reports less for uses such as `at >= 0 ? text.Substring(at + 3) : text`.
* FP0102 reports `char.ToUpper(char)` and `char.ToLower(char)`, which read the current culture: under tr-TR
  `char.ToUpper('i')` gives `'İ'` (measured 2026-12-03 with SDK 11.0.100). FP0106 leaves `char` to the culture-free
  types, so nothing reported them before. The message names `char.ToUpperInvariant` and `char.ToLowerInvariant`. FP0102
  is an error in the core, so a core that calls them fails to build after the update.
* FP0701 and FP0201 count a call that changes a struct receiver as a write of that variable: `MoveNext` or `Reset` of a
  System enumerator and an instance writer of a System collection struct. A lambda that calls `cursor.MoveNext()` on a
  captured `List<int>.Enumerator` now reports FP0701, and a member that calls it on a primary-constructor parameter
  reports FP0201. `ToString`, `Equals` and `GetHashCode` stay silent. Both rules are errors in the core, so such a core
  fails to build after the update.
* The FP0302 message for `Add` of `ImmutableDictionary` and `ImmutableSortedDictionary` says to test the key with
  `TryGetValue` and return `None` when it holds a different value, since `Add` throws only then, or to use
  `SetItem(key, value)` when the new value may replace the old one. It used to lead with `SetItem`, which overwrites
  silently. The finding itself is unchanged.
* The FP0801 message says to list a trusted third-party library in `fprog_pure_apis`, where it said a trusted library.
  In `make eval` (docs/EVAL.md), on the two FP0801 cases where coding agents edited `.globalconfig`, the owner's
  switch, they did so in 5 of 15 trials with the old wording and in 0 of 16 with the new one. The finding is unchanged.
* The FP0104 message says to change the return type to include the updated state alongside any computed result, instead
  of discarding the update. In `make eval` (`docs/EVAL.md`), the two targeted FP0104 cases went from 2 of 10 to 10 of 10
  (p = 0.0004, adapted), and all four measured FP0104 cases passed 20 of 20. The finding itself is unchanged.
* The FP0203 message says to return the updated collection or a new instance from any method that mutated it, instead of
  discarding the change. In `make eval`, `Fp0203_StaticMemberHandsOutStaticState` went from 0 of 5 to 7 of 8 pooled
  (p = 0.0047), and all four FP0203 cases passed 12 of 12. The finding itself is unchanged.
* The FP0302 descriptor message says to return the failure as `Fprog.Option<T>` or `Fprog.Result<T, TError>` rather than
  a stand-in value such as `0`, `""` or an empty collection, and to fail the whole result, not each element, when a
  batch fails on any bad element. In `make eval`, the three targeted FP0302 cases went from 3 of 15
  to 10 of 15 with the new message and the `Fp0302_PartialTextAndRangeMembers` pair fix, and to 15 of 15 after a
  second pair fix in `Fp0302_GuardThatProvesNothing`. The finding itself is unchanged.
* The FP0405 message says to handle the missing or error case explicitly at callers instead of keeping the unchecked
  placeholder value. In `make eval`, `Fp0405_FlagTuple` went from 0 of 5 to 5 of 5 on the aligned pair (p = 0.0040).
  The finding itself is unchanged.

## 0.10.0

* FP0302 reads `TryGetBytes` and `TryGetChars` of `Encoding`, `UTF8Encoding` and `ASCIIEncoding`, which throw on an
  encoding with an exception fallback: on `Encoding.UTF8` and the other static encodings they stay silent, on
  `new UTF8Encoding(false, true)` or an encoding from a variable they report. FP0302 is an error in the core, so a
  core that calls them on such an encoding fails to build after the update. The message for
  `UTF8Encoding.GetByteCount(ReadOnlySpan<char>)` names a static encoding, as its siblings do, in place of
  `new UTF8Encoding()`.
* The FP0102 message for `BitConverter.IsLittleEndian` says to name the byte order of the data format as a constant
  or a parameter. In `make eval` (docs/EVAL.md), coding agents removed `[Fprog.FunctionalCore]` in 2 of 3 trials
  after the old wording and fixed the member in 8 of 8 after the new one. The finding itself is unchanged.
* The FP0801 message names marking a pure type of your own `[Fprog.FunctionalCore]` first, and otherwise says to
  keep the member and its type in the core and take the shell type's result as a parameter. In `make eval`, no
  agent removed the attribute in 50 trials, against 3 of 30 after the old wording. The finding is unchanged.

## 0.9.0

* The rules that run because of `[Fprog.FunctionalCore]`, every rule inside the core and FP0803, report errors by
  default, as FP0901 does: the attribute is the opt-in, so a finding in the core fails `dotnet build` with no
  `.editorconfig` (category `Functional`). A project with findings in its core fails to build after the update.
  `dotnet_analyzer_diagnostic.category-Functional.severity = warning` in `.editorconfig` keeps the warnings of 0.8.0
  while the code moves, and FP0901 stays an error. Lowering FP0102, FP0104, FP0105, FP0201, FP0202, FP0203, FP0801,
  FP0802 or FP0803 weakens the guards of FP0302, which relies on them (README, "Configure").
* FP0403, FP0404, FP0501, FP0502 and FP0503 have the new category `Unions` and stay warnings by default. They run on
  every union in the compilation, marked or not, so a project on C# 15 can adopt them without a functional core.
  `dotnet_analyzer_diagnostic.category-Unions.severity = error` raises them; a line for `category-Functional` no
  longer reaches them.
* Rule titles say what to write: FP0101 "Return a value in place of void in the functional core", FP0102 "Take every
  input of the functional core as an argument", FP0103 "Return every output as part of the result in the functional
  core", FP0104 "Return a changed copy instead of writing through a parameter", FP0105 "Keep state as constructed and
  return a new instance", FP0106 "Pass the culture or comparer explicitly", FP0107 "Use spans in place of pointers and
  unsafe code in the functional core", FP0201 "Keep fields and primary-constructor parameters immutable in the
  functional core", FP0202 "Use init or get-only properties in the functional core", FP0203 "Hold immutable
  collections in the functional core", FP0301 "Return failures as values in the functional core", FP0501 "Write one
  arm or label per union case instead of a catch-all", FP0601 "Work through the static type instead of testing the
  runtime type" and FP0701 "Capture a variable that is assigned once, or pass the value in". A `[SuppressMessage]`
  whose check id carries an old title still matches, since the compiler reads the id up to the `:`.
* FP0302 and FP0102 report from the member table (CLAUDE.md, "The member table"): 3,732 reviewed rows for the
  3,615 framework members that document an exception, have a `Try` sibling, were on the former hand lists or were
  added by hand. A member's row is `total`, `partial`, `limit`, `hidden(kind)` or `effect`. FP0302 reports a
  `partial` member unless the call's constants and the conditions on the way to it meet the row's precondition, and
  FP0102 reports a `hidden` member. The message names what to write instead. The table replaces the lists of
  `Parse`, `Convert`, LINQ operators, `Dequeue`/`Peek`/`Pop` and ambient members.
* Newly reported by FP0302, among others: `Math.Clamp(v, lo, hi)` and `Math.DivRem(a, b)` without a test on
  `lo <= hi` or `b != 0`, `text.Substring(start)` and `text.Substring(0, length)` without a length test,
  `Enumerable.Range(0, count)` without `count >= 0`, `new DateTime(year, month, day)`, `new Uri(text)`,
  `new List<int>(capacity)`, `string.Format(provider, format, …)`, `ImmutableArray<T>.RemoveAt(i)`,
  `ImmutableDictionary.Add`, `ToImmutableDictionary` and `ToDictionary` (duplicate keys), an initializer
  `{ { key, value } }` of a `Dictionary`, `SingleOrDefault`, `TimeZoneInfo.ConvertTimeToUtc`, `Lazy<T>.Value`,
  `SortedSet<T>.GetViewBetween`, `ArgumentException.ThrowIfNullOrWhiteSpace`, and setters such as
  `bits.Length = n`. Constants and tests in the fragment keep the everyday forms silent: `Math.Clamp(v, 0, 100)`,
  `Math.Clamp(x, 0.0, 1.0)`, `Math.Round(amount, 2)`, `Enumerable.Range(0, values.Length)`,
  `text.Length >= 3 ? text.Substring(0, 3) : text`, `parts != 0 ? Math.DivRem(total, parts) : …`,
  `new List<int>(16)`, `text.Split(',', 2, StringSplitOptions.TrimEntries)`.
* A precondition also states facts that the analyzer decides at the call (CLAUDE.md, "The member table"): whether a
  type argument is comparable or holds null, whether a comparer orders by itself, whether a constant format or composite
  format works on a sample of its type, whether a provider is the invariant culture, and whether the keys a
  dictionary receives are distinct constants. A constructor or parser of a reviewed list (`DateTime`,
  `DateTimeOffset`, `TimeSpan`, `Uri`, `Guid`, `Version`, numeric `Parse` with the invariant culture) runs at analysis
  time when its arguments are constants, and a use that succeeds there is a constant. So these stay silent: sorting,
  binary search and extrema with the default comparer over a comparable type (`Array.Sort(values)` over `int`,
  `list.Sort()`, `ImmutableArray<T>.Sort()`, `span.Sort()`, `names.Min()`, `names.MinBy(name => name.Length)`,
  `days.Length > 0 ? days.Min() : …`) or with a comparer of its own; `value.ToString("D4", provider)`,
  `day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)`, `string.Format(CultureInfo.InvariantCulture,
  "{0:N2}", amount)` and `DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
  DateTimeStyles.None, out var day)`; `new DateTime(2026, 1, 1)`, `new Uri("https://example.com")`,
  `Guid.Parse("…")`, `Version.Parse("1.2.3")`, `int.Parse("42", CultureInfo.InvariantCulture)`; and
  `new Dictionary<string, int> { { "a", 1 }, { "b", 2 } }`, `ImmutableDictionary<string, int>.Empty.Add("a",
  1).Add("b", 2)` and `ToDictionary`, `ToImmutableDictionary` or `CreateRange` over pairs written in place with
  distinct constant keys. They report over a type without `IComparable`, an empty source of a value type, a format
  from a variable or one the type rejects, a constant that fails (`new DateTime(2026, 2, 30)`), a repeated key, and
  a key, comparer or source the analyzer cannot read (CLAUDE.md, "Boundaries").
* Two more facts read the call. `replacing` holds when the encoding is `Encoding.UTF8`, `Unicode`,
  `BigEndianUnicode`, `UTF32`, `ASCII` or `Latin1` as written there: these instances are read-only and replace invalid
  bytes and unpaired surrogates, so `Encoding.UTF8.GetString(bytes)`, `Encoding.ASCII.GetBytes(text)`, `GetChars`,
  `GetCharCount`, `GetByteCount`, their span forms `GetString(ReadOnlySpan<byte>)`, `GetCharCount(ReadOnlySpan<byte>)`
  and `GetByteCount(ReadOnlySpan<char>)`, the `EncodingExtensions` sequence forms and `Encoding.Convert` between two of
  them stay silent. An encoding created with `new`, returned by `GetEncoding` or held in a variable, field or parameter
  keeps reporting, since it can carry an exception fallback: with `new UTF8Encoding(false, true)` in `strict`,
  `strict.GetString(span)` throws `DecoderFallbackException` for invalid bytes (measured 2026-12-01). And the result
  of `IndexOf`, `LastIndexOf` and their `Any` forms on a string, a span or a `T[]` is -1 or a position in the searched
  collection: at most `n - 1` for a search for one element, at most `n` for a sequence or a culture-sensitive
  search, whose empty or ignorable needle matches at the end. So `path.Substring(path.LastIndexOf('/') + 1)`,
  `var dot = path.LastIndexOf('.'); dot >= 0 ? path.Substring(dot) : ""`, `text.IndexOf(':') >= 0 ? text[0] : ' '`
  and `text[i]` in `for (var i = text.LastIndexOf('/'); i >= 0; i--)` stay silent, and
  `path.Substring(path.LastIndexOf('/'))` reports, since a path without `/` gives -1 (CLAUDE.md, "The member table"
  and "FP0302: partial members").
* A third fact reads the receiver: `empty` holds when it is the static `Empty` of an immutable or frozen collection,
  written at the call. `WithComparers` of `ImmutableDictionary` and `ImmutableSortedDictionary` throws for keys that
  collide under the new comparer, and `Empty` holds none. So
  `ImmutableSortedDictionary<string, int>.Empty.WithComparers(StringComparer.Ordinal)`, the form FP0106 leads to,
  stays silent, while `WithComparers` on a dictionary from a parameter, a field, a local or `Empty.Add(…)` keeps
  reporting (CLAUDE.md, "The member table").
* Newly reported by FP0102: members that read the local time zone, the platform or process-wide state without naming
  it: `new DateTimeOffset(dateTime)`, the implicit conversion from `DateTime` to `DateTimeOffset`,
  `DateTime.IsDaylightSavingTime()`, `TimeZoneInfo.ConvertTime(dateTime, zone)`, `ConvertTimeToUtc`,
  `ConvertTimeBySystemTimeZoneId`, `BitConverter.IsLittleEndian`, `BitConverter.GetBytes`, `string.Intern`,
  `new Uri(text)`, the clock and time zone behind `DateTime.ParseExact`, and the current culture of a call without a
  culture-taking overload, such as `string.Join(",", numbers)` or the method group `int.Parse`. A call that FP0106
  reports for the current culture gets no FP0102 for it. A row can state when its member reads none of its hidden
  inputs: `DateTime.ToString(format, CultureInfo.InvariantCulture)` with a format without `z`, `K` or `U`, and
  `TryParseExact` with the full year and no zone, or with `AssumeUniversal | AdjustToUniversal`, stay silent;
  `new Uri("https://example.com")` is a constant and stays silent too.
* Newly reported by FP0102: a use of `ImmutableHashSet<T>`, `ImmutableDictionary<TKey, TValue>`, `FrozenSet<T>` or
  `FrozenDictionary<TKey, TValue>` (with their builders, `Keys`, `Values` and `Items`) whose result depends on the
  enumeration order, when the key hashes differently in each process: `string`, tuples, record classes and every key
  outside the integral types, `bool`, `char`, enums, `Guid` and record structs of these. `string.Join(",", names)`,
  `foreach`, a spread into an array, `First`, `ToList`, `ToImmutableArray` and passing the collection as
  `IEnumerable<T>` or `IReadOnlySet<T>` report; membership, size, the collection's own set algebra, set comparison,
  `Any`, `All`, `Count`, `Contains`, `Min`, `Max`, an integral or `decimal` `Sum`, `Order(StringComparer.Ordinal)`,
  a dictionary's `OrderBy(pair => pair.Key, StringComparer.Ordinal)`,
  conversion to another hash-ordered collection or to a sorted one with a comparer, and `Select`, `Where`,
  `SelectMany`, `OfType`, `Cast` and `Distinct` chains that end in one of these stay silent (CLAUDE.md, "Hash order").
  A helper that takes `IReadOnlySet<T>` to test membership reports at its call; type the parameter as the
  collection.
* Newly reported by FP0106: creating a sorted collection of strings that sorts by the current culture, because its
  comparer is missing, a null constant or `Comparer<string>.Default`: `ToImmutableSortedSet()`,
  `ToImmutableSortedDictionary(…)`, `ImmutableSortedSet.Create("z", "a")`, `CreateRange`, `CreateBuilder`,
  `ImmutableSortedSet<string>.Empty`, `WithComparer(null)`, `new SortedSet<string>()`, `new SortedDictionary<string,
  int>()`, `new SortedList<string, int>()` and `ImmutableSortedSet<string> s = ["b", "a"]`. The same calls with
  `StringComparer.Ordinal`, `Empty.WithComparer(StringComparer.Ordinal)` and `[with(StringComparer.Ordinal), …]` stay
  silent, as do sorted collections of other keys.
* New rule FP0304: creating the default `ImmutableArray<T>` inside the core, as `default`,
  `default(ImmutableArray<T>)`, `new ImmutableArray<T>()`, target-typed `new()` or a parameter's default value. It wraps
  no array, so `Length`, the indexer and a list pattern throw `NullReferenceException`. Write `[]` or
  `ImmutableArray<T>.Empty`; `IsDefault` and `IsDefaultOrEmpty` test a value that came from outside the core.
* FP0203 checks the fields and properties of every core type: besides records and readonly structs also classes,
  structs, interfaces and static classes, instance and static members. Newly reported:
  `public static readonly List<int> Shared = new();`, a `Dictionary` in a `static readonly` field,
  `public List<int> Items { get; }` in a sealed class, `private static readonly string[] Names = ["a", "b"];`, and a
  mutable list in a static field that a static member hands out, which FP0105 does not follow. Reported as in records
  before, although the code can be correct: a computed property of type `IEnumerable<T>` or `IReadOnlyList<T>` and a
  `KeyValuePair<TKey, TValue>` field, since the rule reads the declared type. The message adds: sorted with an explicit
  comparer when the order leaves the collection.
* No longer reported: `GetHashCode` of `int`, `long`, `char`, `bool`, `double`, enums, `Guid`, `DateTime`,
  `TimeSpan` and `decimal` (FP0102: the hash comes from the value); `Parse` and `ParseExact` of a type named in
  `fprog_pure_apis` and of a non-framework interface through a type parameter (FP0302: members outside the table
  are trusted).
* `System.Text.Json` and `System.Text.RegularExpressions` are Shell: a core that uses `JsonSerializer`, `Regex` or
  `RegexOptions` gets FP0801. Name them in `fprog_pure_apis` to keep them in the core.
* `make member-table`, the first step of `make check` and of CI, regenerates the candidates from the pinned SDK and
  fails, naming the member, when a candidate has no row or a row has no candidate.
* FP0302 accepts a guard when it keeps every failing value away from the use, and reports the use otherwise
  (CLAUDE.md, "FP0302: partial members"). The condition on the way to a division, an element read or
  `Nullable<T>.Value` has to rule out a zero divisor, an index outside the collection or a null value, read in
  three-valued logic over the understood fragment, and the subjects have to keep their value from the test to the
  use. The unsigned bounds idiom
  `(uint)i < (uint)xs.Length` and a size held in a local (`var n = xs.Length;`) still guard. FP0302 checks what the
  member itself does between the test and the use, and leaves the code it calls to the rules that own its effects
  (FP0102, FP0104, FP0105, FP0201, FP0202, FP0203, FP0801, FP0802, FP0803), so a call between the test and the use keeps
  the guard.
* Newly reported, as the bugs they are: `d == 0 ? a / d : 0`, `i >= xs.Length ? xs[i] : 0`,
  `xs.IsEmpty ? xs[0] : 0`, a test on another index, an earlier `if` whose body falls through, `a / (d - 0.5m)`
  without a guard on `decimal` values, a write or a resizing call between the test and the use (`list.Clear()`,
  `bits.Length = 0`, `this = default` in a struct, a `finally` that runs between a catch filter and its handler,
  `(d = 0) / d`), a `Count` used as a divisor after `RemoveAll`, a getter or view read after the member changes
  what it reads (`keys.Count` after `dict.Clear()`, `view.Count` after the list behind `list.AsReadOnly()` is
  cleared, `cursor.Current` after `cursor.MoveNext()`), a mutating method group such as `Run(items.Clear)`, an
  `await foreach` or `await using` between, `(value as int?).Value` after `value is not null`, a size read from an
  extension property or from a property that a derived type declares with `new`, and a `byte` loop variable that
  wraps around.
* Newly reported although the code can be correct, because the rule cannot prove the guard. Each form is pinned by
  a test in `Fp0302Tests.cs`:
  - a test the fragment does not understand: a bound on a separate parameter (`i < length`), the two indices of
    a two-pointer loop, a copy of the index, a pattern variable, `i * 2 < n`, `&` in place of `&&`, a call such as
    `IsValid(i)`, `Count()`, an element of an element (`grid[r][c]`), a `for` loop that steps by a variable, the
    counter of a `while` loop;
  - a `decimal` divisor with a fractional offset under any guard (`d > 1m ? a / (d - 0.5m) : 0m`);
  - an `in` or `ref readonly` parameter as the collection, the index or the divisor;
  - a resizable collection (`List<T>`, `IReadOnlyList<T>`, a builder), a getter or shared storage tested outside a
    lambda and read inside it;
  - between the test and the read of a resizable collection or a getter: a write to storage or a mutating call on
    anything other than a fresh local or the fields of a value-type local, also when it cannot reach the
    collection (`names.Clear()` for an unrelated `HashSet<string>` parameter), a mutating call that grows it
    (`values.Add(1)`), a `yield return` or an `await`; and, anywhere in the member, a lambda, local function or
    method group that makes such a change;
  - a field without `readonly`, a property with a `set` accessor or a primary-constructor parameter as the subject
    across a `yield return` or an `await`; a static System property such as `DateTime.Now` as the subject;
  - a path condition of more than 1024 atoms, such as a division in a switch section after more than 1024 case
    labels.

  Write the test on the index and the collection's `Length` or `Count`, keep writes and mutating calls out of the
  stretch between the test and the use, or use a total alternative.
* FP0104 and FP0105 follow an own field during construction to what the construction stored there. A constructor
  that stores a parameter's list in a field and clears it (`_items = items; _items.Clear();`) is FP0104, and a
  static constructor that clears a field initialized from another type's static list (`Alias = Store.Items`) is
  FP0105. Before, every write through an own field during construction passed.
* FP0104 and FP0105 follow a wrapper that shares the storage it receives: `new Collection<T>(list)`, the read-only
  views of `System.Collections.ObjectModel`, and an `ArraySegment<T>`, span or memory constructed over an array.
* FP0105 reports `this = …`, and `ref this` handed to a call, in a struct outside its constructors.
* `MoveNext` and `Reset` of a System enumerator and `CollectionsMarshal.SetCount` count as mutating calls for
  FP0104, FP0105 and FP0302: advancing an enumerator that a parameter or a field holds is reported.
* FP0302 counts a change made through the fresh local that the subject or the indexed collection is read from:
  `list.Clear()` on a new list between `list.Count > 0` and `list[0]`, `text.Clear()` before `x / text.Length`,
  `cursor.MoveNext()` between a test on `cursor.Current` and its use, `builder.Count = 0` before `builder[0]`.
  A change through another fresh local still leaves the guard standing.
* FP0302 takes a property from a referenced assembly as automatic when its getter carries the compiler's mark and
  the compiler's marked backing field sits next to it. A build does not import that private field, so a property
  from metadata now counts as a getter: a change between the test and the use, such as clearing a list the
  object holds, makes the guard fail. Before, a `[CompilerGenerated]` mark written by hand on a computed getter
  passed it as plain storage.
* FP0104 and FP0105 follow a call that hands on what it received: a view of its receiver
  (`SortedSet<T>.GetViewBetween`, `GetAlternateLookup` and `TryGetAlternateLookup`, `AsReadOnly`,
  `ArraySegment<T>.Slice`), a node of a `LinkedList<T>` (`Find`, `FindLast`), an element that is a struct carrying
  a reference, and a method declared in source, a member of a core type from a referenced assembly or a delegate
  call that receives reached storage (`Same(list).Clear()`). What is read out of a new object is what its creation
  received: `new[] { list }[0]`, `KeyValuePair.Create(1, list).Value`, `new Holder(list).Items`, `lists.ToList()[0]`,
  `(pair with { Tag = 2 }).Items`. A member that an initializer or `with` assigns holds the assigned value.
* FP0105 reports, as the bugs they are: a core class deriving from `List<T>` or `Collection<T>` that changes
  itself (`Clear()`, `base.Add(…)`, `this[0] = 0`, `ClearItems()`); a write through the `field` keyword outside the
  property's own `set` and `init` accessors (`get => field = 1 - field`, `get => field ??= []`); a write in a lambda
  of a constructor or initializer, and in a local function that a constructor uses as a delegate or calls from a
  lambda, since that code can run after construction (a `Lazy<T>` factory); a derived constructor that writes
  through a field its base type declares (`: base(items) => Items.Clear()`); `Items.Clear()` or `Get().Add(1)` where
  an own computed property or instance method hands out a field.
* FP0104 reports a struct constructor that takes over storage it received and writes through it: `this = other`,
  a deconstruction into `this` or `out this` followed by `Items.Clear()`, and `TryGetValue(key, out _items)` from a
  parameter's dictionary followed by `_items.Clear()`.
* Newly reported although the code can be correct, because FP0104 and FP0105 judge a call by what it receives and
  not by what its body does. Each form is pinned by a test:
  - a write to a fresh object that a source method, constructor or delegate returns after it received the
    caller's storage (`Copy(list).Add(1)` for `Copy(List<int> l) => [.. l]`, `new Snapshot(list).Items.Add(2)`),
    in `Fp0104Tests.cs`;
  - a write to a fresh object that an own computed property or instance method returns (`Computed.Add(1)` for
    `Computed => new()`), in `Fp0105Tests.cs`; a `static` member that needs no state stays silent;
  - a derived constructor that adds to a list its base type created (`Values.Add(first)`), a constructor of a
    class deriving from `List<T>` that adds to itself, and `keys.ToList().ForEach(key => _keys.Add(key))` in a
    constructor. Hand the values to the base constructor, or use a `foreach` loop.
* New rule FP0405 (CLAUDE.md, rule catalog) reports a flag tuple, a tuple type with a `bool` element and an element
  of another type, in the result type of a core method, local function, lambda, property, positional record
  property, indexer, operator, conversion or delegate. It also finds the tuple inside a type argument
  (`IEnumerable<(bool, int)>`), an array, a nullable or a `ref` result, and behind `ValueTuple<…>` or an alias. A
  caller can read `Name` of `(bool Found, string Name)` without reading `Found`. A tuple of `bool` elements alone
  passes, as do flag tuples in fields, parameters and locals.
* New rule FP0901 (CLAUDE.md, rule catalog) reports a switch in the source that turns a rule off for core code: a
  `#pragma warning disable` that names an `FP` rule, or no rule, over lines of a core type, and a `[SuppressMessage]`
  or `[UnconditionalSuppressMessage]` with an `FP` check id on a core type, inside one, or at assembly or module level
  where the compiler applies it to core code. It has severity `Error` and the tag `NotConfigurable`: under
  `#pragma warning disable FP0901`, `<NoWarn>` and `severity = none` in `.editorconfig` its findings stay, so a
  project with such a switch in its core fails to build until the code changes as the silenced finding says. An
  attribute's finding has no source location, because the attribute would suppress it there; the message names the
  file and line. `.editorconfig`, `.globalconfig` and `<NoWarn>` stay the owner's switches for the other rules.
  `[assembly: SuppressMessage("…", "FP0901")]` switches FP0901 itself off; the README gives a CI check for it.
* The package compiles `Fprog.Option<T>` (cases `Some<T>` and `None`) and `Fprog.Result<T, TError>` (cases `Ok<T>`
  and `Error<TError>`) from the source file `contentFiles/cs/any/Fprog/FprogTypes.cs` into a project that defines
  `FPROG_TYPES`. The types are `public` and marked `[Fprog.FunctionalCore]`. Define the symbol in the project that
  owns the domain; the projects that reference it use the same types (README, "No value").
* FP0103, FP0301, FP0302 and FP0303 name `Fprog.Option<T>`, `Fprog.Result<T, TError>` and `FPROG_TYPES` in their
  messages. FP0302 names them ahead of the member table's alternative, and its dictionary, position, division and
  downcast forms each name an alternative of their own in place of a shared list. The member table no longer
  suggests a fallback value: `Nullable<T>.Value`, `Convert.ToChar(string)`, `Enumerable.Min` over `decimal` and
  `Enumerable.Average` with an `int` selector name a test or a nullable result, and `First`, `Last`, `ElementAt` and
  the `ImmutableSortedSet<T>` indexer name a list pattern or a bounds test ahead of a `…OrDefault` sibling, which
  they keep for a nullable element type.

## 0.8.0

* The analyzer assembly is now `ANcpLua.Fprog.Analyzers.dll`. A normal NuGet `PackageReference` loads
  it automatically. Scripts and explicit analyzer references that use the old filename should switch
  from `analyzers/dotnet/cs/ancplua-fprog.dll` to `analyzers/dotnet/cs/ANcpLua.Fprog.Analyzers.dll`.

## 0.7.0

* FP0104 and FP0105 follow references in a tuple local through both its element names and its `ItemN` fields.
  If `pair.Items` holds a caller's list or a field's list, `pair.Items.Add(item)` is reported. Replacing that
  element with a fresh list leaves writes through it silent and preserves the checks on the other elements.
* FP0106 accepts a supplied `IComparable<string>` in a binary search on a string span. Passing a string as the
  comparable still gets FP0106 because its `CompareTo` uses the current culture.
* FP0502 checks switches against the most derived class constraint of a type parameter. When the bounds are
  `Shape` and its closed subclass `Polygon`, only polygon cases need labels, in either constraint order.
  If the most derived class is open, sealed or has an incomplete case list, FP0601 applies its ordinary
  type-parameter checks in the functional core.

## 0.6.0

* FP0106 reports each string key in a LINQ to Objects `orderby` that uses the default string comparer. Use `OrderBy` or
  `ThenBy` and pass `StringComparer.Ordinal` for culture-independent ordering.
* FP0106 also identifies `Comparer<string>.Default` when passed explicitly to a checked sorting or search method.
  Sorting a span with `StringComparer.Ordinal` or a supplied comparer is accepted.
* FP0302 accepts one-argument scalar `System.Convert` overloads that succeed for every input of the declared
  type, in both calls and method groups. `ToInt32(byte)` is accepted. `ToInt32(long)` is reported because it
  can overflow.
* FP0701 counts a captured variable passed as the writable `ref` receiver of an extension method, property or
  indexer. A setter that reassigns a by-value struct receiver changes its local copy.

## 0.5.0

* FP0801 and FP0802 report an extension method of a Shell or Async class that a clause of a query expression
  binds, as in `from line in input select line.Length` with a `Select` extension outside the core.

## 0.4.0

* A type parameter constrained to a closed class that is also a hand-written union is matched by the subtypes of
  that class. FP0502 asks for those subtypes, and where the compiler cannot list them, FP0601 applies in place of
  FP0501, FP0502 and FP0503.
* FP0502 reports a `switch` statement on a `union` value behind a cast, as in `switch ((object)choice)`: there
  the labels test the union itself and no case is handled.
* FP0801 and FP0802 report an extension method of a Shell or Async class that a `foreach`, an `await`, a
  deconstruction or a positional pattern binds without naming it.
* FP0501 allows a pattern that names the only case of a union also when that case is `object` or an interface.
* FP0104 and FP0105 follow each element of a tuple local on its own around a cycle of assignments. An element
  that is refilled with a fresh value is no longer reported.

## 0.3.0

* FP0104 and FP0105 follow a value through a tuple conversion and through wrapping in or unwrapping from
  `Nullable<T>`. A write such as `chosen.Values[0] = 0` after
  `(IList<int> Values, int Kind) chosen = useFixed ? (fixedScores, 0) : (openScores, 1);` is now reported.

## 0.2.0

* Faster analysis of functional-core boundaries, mutation through aliases and union cases.
* FP0501, FP0502 and FP0503 leave a constructed `closed` class or record to the compiler when it cannot list all
  cases. FP0601 treats a type parameter constrained to one like other type parameters.
* FP0404 allows default construction of hand-written union structs whose `Value` property is computed, and
  construction with an object initializer that assigns `Value`.
* FP0104 and FP0105 follow a value through a target-typed `?:` or `switch` expression, as in
  `Shape shape = pick ? square : triangle;`. A write through such a local is now reported.
* FP0104 and FP0105 no longer report a write to a loop variable or deconstruction target that a user-defined
  conversion created.
* FP0502 reports an unhandled case also when a label has a catch-all on a property, as in
  `case Paid { Payment: var payment }:`, and accepts an `and` pattern whose sides both cover the case.

## 0.1.0

First release.

* 24 rules for C# 15 on .NET 11, all with category `Functional` and severity `Warning`. Every message says what to
  write instead.
* Inside types marked `[Fprog.FunctionalCore]`, and inside every type of an assembly marked
  `[assembly: Fprog.FunctionalCore]`:
  * purity: FP0101 (no `void` results), FP0102 (no hidden inputs or mutable static state), FP0103 (no `ref` or `out`
    parameters), FP0104 (no writes into memory the caller owns), FP0105 (no state change after construction), FP0106
    (no dependence on the current culture), FP0107 (no pointers or `unsafe`);
  * immutability: FP0201 (fields), FP0202 (set accessors), FP0203 (mutable collections in records and readonly
    structs);
  * totality: FP0301 (no `throw`), FP0302 (no partial operations), FP0303 (no `null`, `default` or `!` for a missing
    result);
  * shape: FP0401 (classes and records are `sealed`, `static` or `closed`), FP0601 (no runtime type tests, no
    `dynamic`), FP0701 (closures capture variables that are assigned once);
  * effects: FP0801 (shell types and `lock` stay outside), FP0802 (asynchronous types and `async` stay outside).
* On every `union` type and `closed` class of the compilation: FP0403 (cases are `sealed` or `closed`), FP0404 (no
  empty union value), FP0501 (no catch-all), FP0502 (a `switch` statement handles every case), FP0503 (a case is
  picked in a `switch`).
* Outside the core: FP0803 (core classes and interfaces are implemented inside the core).
* The package compiles `Fprog.FunctionalCoreAttribute` into the referencing project as an internal type.
  `FPROG_NO_ATTRIBUTES` leaves it out.
* `fprog_pure_apis` in `.editorconfig` or `.globalconfig` names libraries you trust to be pure.
* Requires the .NET 11 SDK 11.0.100 or later; the analyzers are compiled against Roslyn 5.12.0.
