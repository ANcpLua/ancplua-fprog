using System;
using System.Collections;
using System.Globalization;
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
        Assert.IsTrue(double.IsPositiveInfinity(System.Numerics.Vector.Divide(new System.Numerics.Vector<double>(1.0), 0.0)[0]));
        Assert.IsTrue(double.IsNaN(System.Numerics.Vector.Divide(System.Numerics.Vector<double>.Zero, System.Numerics.Vector<double>.Zero)[0]));
        Assert.IsTrue(float.IsPositiveInfinity((new System.Numerics.Vector<float>(1f) / 0f)[0]));
        Assert.IsTrue(float.IsNaN((System.Numerics.Vector<float>.Zero / System.Numerics.Vector<float>.Zero)[0]));
        var zero = 0;
        Assert.ThrowsExactly<DivideByZeroException>(() => new System.Numerics.Vector<int>(1) / zero);
        Assert.ThrowsExactly<DivideByZeroException>(() => System.Numerics.Vector.Divide(new System.Numerics.Vector<int>(1), System.Numerics.Vector<int>.Zero));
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
                OrderOneAfterZero<System.Numerics.BFloat16>(),
                OrderOneAfterZero<System.Numerics.Decimal32>(),
                OrderOneAfterZero<System.Numerics.Decimal64>(),
                OrderOneAfterZero<System.Numerics.Decimal128>()
            ];
            return (text, free);
        }

        static int OrderOneAfterZero<T>() where T : System.Numerics.INumberBase<T>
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

        Assert.ThrowsExactly<NotSupportedException>(() => _ = default(System.Numerics.Vector<decimal>) / 1m);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = System.Numerics.Vector.Divide(default(System.Numerics.Vector<char>), 'a'));
        Assert.IsTrue(System.Numerics.Vector<byte>.IsSupported && System.Numerics.Vector<sbyte>.IsSupported
                      && System.Numerics.Vector<short>.IsSupported && System.Numerics.Vector<ushort>.IsSupported
                      && System.Numerics.Vector<int>.IsSupported && System.Numerics.Vector<uint>.IsSupported
                      && System.Numerics.Vector<long>.IsSupported && System.Numerics.Vector<ulong>.IsSupported
                      && System.Numerics.Vector<nint>.IsSupported && System.Numerics.Vector<nuint>.IsSupported
                      && System.Numerics.Vector<float>.IsSupported && System.Numerics.Vector<double>.IsSupported);
        Assert.IsFalse(System.Numerics.Vector<decimal>.IsSupported || System.Numerics.Vector<char>.IsSupported
                       || System.Numerics.Vector<Half>.IsSupported || System.Numerics.Vector<bool>.IsSupported);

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
}
