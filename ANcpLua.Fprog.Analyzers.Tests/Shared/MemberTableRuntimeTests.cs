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
