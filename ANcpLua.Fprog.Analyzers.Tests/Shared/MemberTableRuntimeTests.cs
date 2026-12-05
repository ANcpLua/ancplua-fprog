using System;
using System.Collections;
using System.Globalization;
using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests.Shared;

/// <summary>
///     Runtime measurements backing member table rows (docs/model/purity.md, "The member table"; docs/rules/FP0102.md).
/// </summary>
[TestClass]
public sealed class MemberTableRuntimeTests(TestContext testContext)
{
    /// <summary>
    ///     floating(T): a division of <c>Vector&lt;float&gt;</c> or <c>Vector&lt;double&gt;</c> by zero gives an infinity or
    ///     NaN and throws nothing, while <c>Vector&lt;int&gt;</c> throws <see cref="DivideByZeroException" />
    ///     (docs/model/purity.md, "The member table").
    /// </summary>
    [TestMethod]
    public void VectorDivision_FloatingPointByZeroThrowsNothing()
    {
        Assert.IsTrue(double.IsPositiveInfinity(Vector.Divide(new Vector<double>(1.0), 0.0)[0]));
        Assert.IsTrue(double.IsNaN(Vector.Divide(Vector<double>.Zero, Vector<double>.Zero)[0]));
        Assert.IsTrue(float.IsPositiveInfinity((new Vector<float>(1f) / 0f)[0]));
        Assert.IsTrue(float.IsNaN((Vector<float>.Zero / Vector<float>.Zero)[0]));
        var zero = 0;
        Assert.ThrowsExactly<DivideByZeroException>(() => new Vector<int>(1) / zero);
        Assert.ThrowsExactly<DivideByZeroException>(() => Vector.Divide(new Vector<int>(1), Vector<int>.Zero));
    }

    private const string RegisteredScheme = "fprog-probe-reg";
    private const string UnregisteredScheme = "fprog-probe-unreg";

    [TestMethod]
    public void UriParserRegistry_MeasureTryCreateAndIsWellFormed()
    {
        if (!UriParser.IsKnownScheme(RegisteredScheme))
            UriParser.Register(new GenericUriParser(GenericUriParserOptions.NoFragment), RegisteredScheme, 0);

        var okReg = Uri.TryCreate(
            new Uri($"{RegisteredScheme}://h/a/b/"),
            new Uri("../c/./d#f", UriKind.Relative),
            out var uriReg);
        var okUnreg = Uri.TryCreate(
            new Uri($"{UnregisteredScheme}://h/a/b/"),
            new Uri("../c/./d#f", UriKind.Relative),
            out var uriUnreg);

        var wfReg = Uri.IsWellFormedUriString($"{RegisteredScheme}://h/a/../b#f", UriKind.Absolute);
        var wfUnreg = Uri.IsWellFormedUriString($"{UnregisteredScheme}://h/a/../b#f", UriKind.Absolute);

        testContext.WriteLine($"TryCreate(Uri, Uri): reg=({okReg}, {uriReg?.AbsoluteUri}) unreg=({okUnreg}, {uriUnreg?.AbsoluteUri})");
        testContext.WriteLine($"IsWellFormedUriString: reg={wfReg} unreg={wfUnreg}");

        Assert.IsTrue(okReg);
        Assert.IsTrue(okUnreg);
        Assert.IsNotNull(uriReg);
        Assert.IsNotNull(uriUnreg);
        Assert.AreEqual($"{RegisteredScheme}://h/a/c/d%23f", uriReg.AbsoluteUri);
        Assert.AreEqual($"{UnregisteredScheme}://h/a/c/d#f", uriUnreg.AbsoluteUri);
        Assert.AreNotEqual(uriReg.AbsoluteUri, uriUnreg.AbsoluteUri);

        // The constructor over two Uri values combines them the same way, so the base's registered parser decides it too.
        var built = new Uri(new Uri($"{RegisteredScheme}://h/a/b/"), new Uri("../c/./d#f", UriKind.Relative));
        var builtUnregistered = new Uri(new Uri($"{UnregisteredScheme}://h/a/b/"), new Uri("../c/./d#f", UriKind.Relative));
        testContext.WriteLine($"new Uri(Uri, Uri): reg={built.AbsoluteUri} unreg={builtUnregistered.AbsoluteUri}");
        Assert.AreEqual($"{RegisteredScheme}://h/a/c/d%23f", built.AbsoluteUri);
        Assert.AreEqual($"{UnregisteredScheme}://h/a/c/d#f", builtUnregistered.AbsoluteUri);

        Assert.IsFalse(wfReg);
        Assert.IsTrue(wfUnreg);
    }

    /// <summary>
    ///     exact(array): a writable span or memory over an array of reference type checks that the array is exactly
    ///     <c>T[]</c> and throws <see cref="ArrayTypeMismatchException" /> for an array of a derived element type, while a
    ///     read-only view and an array of a value type pass (docs/model/purity.md, "The member table").
    /// </summary>
    [TestMethod]
    public void WritableSpanOverACovariantArray_Measure()
    {
        var values = (object[])Array.CreateInstance(typeof(string), 2);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = new Span<object>(values));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = new Span<object>(values, 0, 1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = new Memory<object>(values));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = new Memory<object>(values, 0, 1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = values.AsSpan());
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = values.AsSpan(1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = values.AsSpan(0, 1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = values.AsSpan(1..));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = values.AsMemory());
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = values.AsMemory(1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => Convert(values));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = (Memory<object>)values);

        ReadOnlySpan<object> view = values;
        Assert.IsNull(view[1]);
        Assert.IsNull(new ReadOnlyMemory<object>(values).Span[1]);
        return;

        static void Convert(object[] array)
        {
            Span<object> span = array;
            span[0] = "unreached";
        }
    }

    /// <summary>
    ///     culturefree(comparer): <c>Comparer&lt;string&gt;.Default</c> orders "ä" and "z" one way under de-DE and the other
    ///     under sv-SE, while the default comparers of numbers, dates, chars and tuples of them give the same order under
    ///     both (docs/model/purity.md, "The member table").
    /// </summary>
    [TestMethod]
    public void DefaultComparer_MeasureCurrentCulture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var german = Orders();
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            var swedish = Orders();
            testContext.WriteLine($"de-DE {german.Text} sv-SE {swedish.Text}");
            Assert.AreNotEqual(german.Text, swedish.Text);
            Assert.AreSequenceEqual(german.Free, swedish.Free);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }

        return;

        // The signs stay numbers: formatted under sv-SE, -1 reads with U+2212 as its minus sign.
        static (int Text, int[] Free) Orders()
        {
            var text = Order("ä", "z");
            int[] free =
            [
                Order(-1, 2),
                Order('ä', 'z'),
                Order(DateTime.MinValue, DateTime.MaxValue),
                Order((1, 'ä'), (1, 'z')),
                Order<DayOfWeek?>(DayOfWeek.Sunday, null),
                OrderOneAfterZero<BFloat16>(),
                OrderOneAfterZero<Decimal32>(),
                OrderOneAfterZero<Decimal64>(),
                OrderOneAfterZero<Decimal128>()
            ];
            return (text, free);
        }

        static int OrderOneAfterZero<T>() where T : INumberBase<T>
        {
            return Order(T.One, T.Zero);
        }

        // Comparer<T>.Default as an untyped Sort receives it, read through a type parameter.
        static int Order<T>(T first, T second)
        {
            return Math.Sign(System.Collections.Generic.Comparer<T>.Default.Compare(first, second));
        }
    }

    /// <summary>
    ///     The run-time behaviour behind the fixes of the 0.13.0 review (docs/rules/FP0302.md): a fractional held size,
    ///     a conditional reference into a covariant array, the StringBuilder indexer, a deconstruction into an
    ///     ObservableCollection, Vector&lt;T&gt; over an unsupported type, Array.Fill, ArraySegment and AsMemory(string, Range).
    /// </summary>
    [TestMethod]
    public void Review013_Measure()
    {
        int[] empty = [];
        decimal below = empty.Length - 0.5m;
        Assert.ThrowsExactly<ArgumentException>(() => Math.Clamp(0m, 0m, below));

        var covariant = (object[])Array.CreateInstance(typeof(string), 1);
        object fallback = 0;
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => AssignThroughCondition(covariant, true, fallback));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => TouchThroughCondition(covariant, true, fallback));

        var sb = new System.Text.StringBuilder("x");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => sb[0] = sb.Clear().Length == 0 ? 'a' : 'b');
        var empties = new System.Text.StringBuilder();
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = empties[^1]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empties[^1] = 'a');

        var observed = new System.Collections.ObjectModel.ObservableCollection<int> { 10, 20 };
        observed.CollectionChanged += (_, _) =>
        {
            if (observed.Count > 0)
                observed.Clear();
        };
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => (observed[0], observed[1]) = (1, 2));

        Assert.ThrowsExactly<NotSupportedException>(() => _ = default(Vector<decimal>) / 1m);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector.Divide(default(Vector<char>), 'a'));
        Assert.IsTrue(Vector<byte>.IsSupported && Vector<sbyte>.IsSupported
                      && Vector<short>.IsSupported && Vector<ushort>.IsSupported
                      && Vector<int>.IsSupported && Vector<uint>.IsSupported
                      && Vector<long>.IsSupported && Vector<ulong>.IsSupported
                      && Vector<nint>.IsSupported && Vector<nuint>.IsSupported
                      && Vector<float>.IsSupported && Vector<double>.IsSupported);
        Assert.IsFalse(Vector<decimal>.IsSupported || Vector<char>.IsSupported
                       || Vector<Half>.IsSupported || Vector<bool>.IsSupported);

        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => Array.Fill(covariant, 1));
        Array.Fill(covariant, "text");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Array.Fill(new int[1], 1, 0, 5));
        var segment = new ArraySegment<object>(covariant);
        Assert.AreEqual("text", segment[0]);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => segment[0] = 1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = "ab".AsMemory(0..5));
        return;

        static object AssignThroughCondition(object[] slots, bool flag, object other)
        {
            (flag ? ref slots[0] : ref other) = 1;
            return other;
        }

        static void TouchThroughCondition(object[] slots, bool flag, object other) => Touch(ref flag ? ref slots[0] : ref other);

        static void Touch(ref object slot) => slot = slot is string ? 1 : 2;
    }

    /// <summary>
    ///     From the review of 9d27154: a default boxed into an object[] that is a string[] throws, and a user-defined
    ///     conversion of a compound operand runs after the access and before the setter (docs/rules/FP0302.md).
    /// </summary>
    [TestMethod]
    public void Review013Followup_Measure()
    {
        var covariant = (object[])Array.CreateInstance(typeof(string), 1);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => covariant[0] = default(int));
        covariant[0] = null!;
        Assert.IsNull(covariant[0]);

        var items = new System.Collections.Generic.List<int> { 1 };
        var box = new ClearingBox(items);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => items[0] += box);
        Assert.IsEmpty(items);
    }

    // Clears the list that holds the value it converts for.
    private sealed class ClearingBox(System.Collections.Generic.List<int> owner)
    {
        public static implicit operator int(ClearingBox box)
        {
            box.Owner.Clear();
            return 1;
        }

        private System.Collections.Generic.List<int> Owner { get; } = owner;
    }

    /// <summary>
    ///     N2 and N3 of the 0.14.0 review: a null store through an ArraySegment over a covariant array, Array.Fill with
    ///     null, with a count of 0 and over an empty array throw nothing, while a value of another type does
    ///     (docs/model/purity.md, nullvalue).
    /// </summary>
    [TestMethod]
    public void Review014_Measure()
    {
        var covariant = (object?[])Array.CreateInstance(typeof(string), 2);
        var segment = new ArraySegment<object?>(covariant);
        segment[0] = null;
        Assert.IsNull(segment[0]);
        Array.Fill(covariant, null);
        Array.Fill(covariant, 1, 0, 0);
        var empty = (object[])Array.CreateInstance(typeof(string), 0);
        Array.Fill(empty, 1);
        Assert.IsEmpty(empty);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => Array.Fill(covariant, 1, 0, 1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => segment[1] = 1);
    }

    [TestMethod]
    public void CaseInsensitiveComparer_MeasureCurrentCulture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var ctorTr = new CaseInsensitiveComparer().Compare("i", "I");
            var defTr = CaseInsensitiveComparer.Default.Compare("i", "I");
            var invTr = CaseInsensitiveComparer.DefaultInvariant.Compare("i", "I");

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var ctorInv = new CaseInsensitiveComparer().Compare("i", "I");
            var defInv = CaseInsensitiveComparer.Default.Compare("i", "I");
            var invInv = CaseInsensitiveComparer.DefaultInvariant.Compare("i", "I");

            testContext.WriteLine($"CaseInsensitiveComparer(\"i\", \"I\"): tr-TR=(ctor:{ctorTr}, Default:{defTr}, DefaultInvariant:{invTr}) invariant=(ctor:{ctorInv}, Default:{defInv}, DefaultInvariant:{invInv})");

            Assert.AreNotEqual(0, ctorTr);
            Assert.AreNotEqual(0, defTr);
            Assert.AreEqual(0, invTr);
            Assert.AreEqual(0, ctorInv);
            Assert.AreEqual(0, defInv);
            Assert.AreEqual(0, invInv);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    /// <summary>
    ///     Measures every <c>ArraySegment&lt;T&gt;</c> constructor, slice, span/memory accessor, conversion and copy form
    ///     across <c>default</c>, <c>Empty</c>, exact arrays and covariant arrays (docs/rules/FP0302.md, "Covariant arrays").
    /// </summary>
    [TestMethod]
    public void ArraySegmentForms_Measure()
    {
        var cov = (object[])Array.CreateInstance(typeof(string), 2);
        var exactObj = new object[2];
        var ints = new[] { 10, 20 };

        // Constructors and implicit T[] -> ArraySegment<T> do not perform covariant element checks.
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new ArraySegment<object>(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new ArraySegment<object>(null!, 0, 0));
        Assert.HasCount(2, new ArraySegment<object>(cov));
        Assert.HasCount(2, new ArraySegment<object>(cov, 0, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = new ArraySegment<int>(ints, -1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = new ArraySegment<int>(ints, 0, -1));
        Assert.ThrowsExactly<ArgumentException>(() => _ = new ArraySegment<int>(ints, 1, 2));
        ArraySegment<object> fromNull = null!;
        Assert.IsEmpty(fromNull);
        ArraySegment<object> fromCov = cov;
        Assert.HasCount(2, fromCov);

        ArraySegment<int> defInt = default;
        ArraySegment<object> defObj = default;
        var newObj = new ArraySegment<object>();
        var emptyObj = ArraySegment<object>.Empty;
        var covSeg = new ArraySegment<object>(cov);
        var covZero = new ArraySegment<object>(cov, 0, 0);
        var exactSeg = new ArraySegment<object>(exactObj);
        var intSeg = new ArraySegment<int>(ints);

        // Slice throws InvalidOperationException on default even for index 0, and ArgumentOutOfRangeException out of range.
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = defInt.Slice(0));
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = defInt.Slice(0, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.Slice(3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.Slice(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.Slice(1, 2));
        Assert.HasCount(2, covSeg.Slice(0));
        Assert.HasCount(1, covSeg.Slice(0, 1));

        // default, new ArraySegment<T>() and Empty produce empty writable views without throwing.
        Assert.IsTrue(defInt.AsSpan().IsEmpty);
        Assert.IsTrue(defObj.AsSpan().IsEmpty);
        Assert.IsTrue(newObj.AsSpan().IsEmpty);
        Assert.IsTrue(emptyObj.AsSpan().IsEmpty);
        Assert.IsTrue(defInt.AsMemory().IsEmpty);
        Assert.IsTrue(defObj.AsMemory().IsEmpty);
        Assert.IsTrue(newObj.AsMemory().IsEmpty);
        Assert.IsTrue(emptyObj.AsMemory().IsEmpty);
        Assert.IsTrue(defInt.AsSpan(0).IsEmpty);
        Assert.IsTrue(defInt.AsSpan(0, 0).IsEmpty);
        Assert.IsTrue(defInt.AsSpan(^0).IsEmpty);
        Assert.IsTrue(defInt.AsSpan(0..0).IsEmpty);
        Assert.IsTrue(defInt.AsMemory(0).IsEmpty);
        Assert.IsTrue(defInt.AsMemory(0, 0).IsEmpty);
        Assert.IsTrue(defObj.AsSpan(0).IsEmpty);
        Assert.IsTrue(defObj.AsSpan(0, 0).IsEmpty);
        Assert.IsTrue(defObj.AsMemory(0).IsEmpty);
        Assert.IsTrue(defObj.AsMemory(0, 0).IsEmpty);
        Assert.IsTrue(((Span<object>)defObj).IsEmpty);
        Assert.IsTrue(((Span<object>)newObj).IsEmpty);
        Assert.IsTrue(((Span<object>)emptyObj).IsEmpty);
        Assert.IsTrue(((Memory<object>)defObj).IsEmpty);
        Assert.IsTrue(((Memory<object>)newObj).IsEmpty);
        Assert.IsTrue(((Memory<object>)emptyObj).IsEmpty);

        // Exact and value-type segments succeed in range and throw ArgumentOutOfRangeException out of range.
        Assert.HasCount(2, exactSeg.AsSpan());
        Assert.HasCount(2, exactSeg.AsMemory());
        Assert.HasCount(2, (Span<object>)exactSeg);
        Assert.HasCount(2, (Memory<object>)exactSeg);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.AsSpan(3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.AsSpan(1, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.AsSpan(^3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.AsSpan(0..3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.AsMemory(3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = intSeg.AsMemory(1, 2));

        // Every writable Span/Memory form over a covariant ArraySegment<object> throws ArrayTypeMismatchException,
        // including zero-length segments and zero-length slices.
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan());
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covZero.AsSpan());
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsMemory());
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covZero.AsMemory());
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan(0));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan(0, 0));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan(0, 1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan(^1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan(0..0));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsSpan(0..1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsMemory(0));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsMemory(0, 0));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = covSeg.AsMemory(0, 1));
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = (Span<object>)covSeg);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = (Span<object>)covZero);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = (Memory<object>)covSeg);
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => _ = (Memory<object>)covZero);

        // Read-only views never throw on default or covariant segments; ToArray on them is safe too.
        ReadOnlySpan<object> roCovSpan = covSeg;
        ReadOnlyMemory<object> roCovMem = covSeg;
        ReadOnlySpan<object> roDefSpan = defObj;
        ReadOnlyMemory<object> roDefMem = defObj;
        Assert.HasCount(2, roCovSpan);
        Assert.HasCount(2, roCovMem);
        Assert.IsTrue(roDefSpan.IsEmpty);
        Assert.IsTrue(roDefMem.IsEmpty);
        Assert.HasCount(2, roCovSpan.ToArray());
        Assert.IsEmpty(roDefSpan.ToArray());

        // ToArray, GetEnumerator and direct collection spread throw InvalidOperationException on default.
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = defInt.ToArray());
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = defInt.GetEnumerator());
        Assert.ThrowsExactly<InvalidOperationException>(() => { int[] _ = [.. defInt]; });
        Assert.ThrowsExactly<ArrayTypeMismatchException>(() => covSeg[0] = 1);
        covSeg[0] = null!;
    }

    /// <summary>
    ///     Measures the 94 generic <c>Vector</c> / <c>Vector&lt;T&gt;</c> members surfaced by candidate signal 6
    ///     (docs/model/purity.md, "The member table"): every one throws <see cref="NotSupportedException" /> on
    ///     unsupported element types, <c>CreateHarmonicSequence</c> also throws <see cref="DivideByZeroException" /> on
    ///     integral zero lane denominators (succeeding on <c>float</c>/<c>double</c>), the 12 supported types succeed on
    ///     all 80 lane/shift members and 3 other sequence factories, and <c>Vector&lt;T&gt;.IsSupported</c> never throws.
    /// </summary>
    [TestMethod]
    public void VectorSignal6Candidates_Measure()
    {
        Assert.IsFalse(Vector<decimal>.IsSupported);
        Assert.IsFalse(Vector<char>.IsSupported);
        Assert.IsFalse(Vector<Half>.IsSupported);
        Assert.IsFalse(Vector<bool>.IsSupported);
        Assert.IsFalse(Vector<Int128>.IsSupported);

        // CreateHarmonicSequence throws DivideByZeroException on integral zero denominators (including byte wrap-around)
        // and never throws on float or double.
        Assert.ThrowsExactly<DivideByZeroException>(() => _ = Vector.CreateHarmonicSequence(0, 1));
        Assert.ThrowsExactly<DivideByZeroException>(() => _ = Vector.CreateHarmonicSequence(1, -1));
        Assert.ThrowsExactly<DivideByZeroException>(() => _ = Vector.CreateHarmonicSequence((byte)255, (byte)1));
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector.CreateHarmonicSequence(1m, 1m));
        Assert.IsTrue(float.IsPositiveInfinity(Vector.CreateHarmonicSequence(0f, 0f)[0]));
        Assert.IsTrue(float.IsNaN(Vector.CreateHarmonicSequence(float.NaN, 0f)[0]));
        Assert.IsTrue(double.IsPositiveInfinity(Vector.CreateHarmonicSequence(0d, 0d)[0]));

        // C# 14 extension static properties throw NotSupportedException on constrained unsupported types (Half/decimal).
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<Half>.E);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<decimal>.E);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<Half>.Epsilon);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<Half>.NaN);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<Half>.NegativeInfinity);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<decimal>.NegativeOne);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<Half>.NegativeZero);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<decimal>.Pi);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<Half>.PositiveInfinity);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<decimal>.SignSequence);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = Vector<decimal>.Tau);
        Assert.AreEqual(float.E, Vector<float>.E[0]);
        Assert.AreEqual(-1, Vector<int>.NegativeOne[0]);
        Assert.AreEqual(1, Vector<int>.SignSequence[0]);

        // Shift operators on Vector<T> throw NotSupportedException on unsupported types and succeed even on float/double.
        var dec = default(Vector<decimal>);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = dec << 1);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = dec >> 1);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = dec >>> 1);
        _ = new Vector<float>(1f) << 1;
        _ = new Vector<double>(1d) >> 1;
        _ = new Vector<int>(-1) >>> 1;

        // Edge cases on SquareRoot and sequence factories do not throw on supported types.
        _ = Vector.SquareRoot(new Vector<int>(int.MinValue));
        _ = Vector.SquareRoot(new Vector<float>(-1f));
        _ = Vector.CreateSequence(int.MaxValue, 1);
        _ = Vector.CreateAlternatingSequence(1, -1);
        _ = Vector.CreateGeometricSequence(int.MaxValue, int.MaxValue);

        // Sweep every single-type-parameter public static method on Vector returning or accepting Vector<T>
        // (excluding pointer/span/byref and index/division members tested elsewhere) on both Half/decimal and float.
        var checkedCount = 0;
        var unsupportedTypes = new[] { typeof(decimal), typeof(Half) };
        foreach (var method in typeof(Vector).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            if (!method.IsGenericMethodDefinition || method.GetGenericArguments().Length != 1)
                continue;

            var parameters = method.GetParameters();
            var touchesVector = IsGenericVector(method.ReturnType);
            var skip = false;
            foreach (var parameter in parameters)
            {
                if (parameter.ParameterType.IsPointer || parameter.ParameterType.IsByRef || parameter.ParameterType.Name.Contains("Span", StringComparison.Ordinal))
                    skip = true;
                if (IsGenericVector(parameter.ParameterType))
                    touchesVector = true;
            }

            if (skip || !touchesVector || method.Name is "GetElement" or "WithElement" or "Divide" or "CreateHarmonicSequence")
                continue;

            var threwOnUnsupported = false;
            foreach (var bad in unsupportedTypes)
            {
                System.Reflection.MethodInfo bound;
                try
                {
                    bound = method.MakeGenericMethod(bad);
                }
                catch (ArgumentException)
                {
                    continue;
                }

                var callArgs = MakeDefaults(bound, bad);
                var thrown = Assert.ThrowsExactly<System.Reflection.TargetInvocationException>(() => bound.Invoke(null, callArgs));
                Assert.IsInstanceOfType<NotSupportedException>(thrown.InnerException, $"{method.Name}<{bad.Name}>");
                threwOnUnsupported = true;
            }

            Assert.IsTrue(threwOnUnsupported, $"{method.Name} matched no unsupported probe type");

            var good = method.MakeGenericMethod(typeof(float));
            good.Invoke(null, MakeDefaults(good, typeof(float)));
            checkedCount++;
        }

        Assert.IsGreaterThanOrEqualTo(90, checkedCount);
        return;

        static bool IsGenericVector(Type type) =>
            type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Vector<>);

        static object[] MakeDefaults(System.Reflection.MethodInfo method, Type elem)
        {
            var parameters = method.GetParameters();
            var values = new object[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
                values[i] = parameters[i].ParameterType == elem
                    ? Activator.CreateInstance(elem)!
                    : Activator.CreateInstance(parameters[i].ParameterType)!;
            return values;
        }
    }
}
