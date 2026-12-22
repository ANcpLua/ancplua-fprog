using System;
using System.Linq;
using ancplua_fprog.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests.Shared;

[TestClass]
public sealed class FpDescriptorsTests
{
    /// <summary>The rules that run on every union in the compilation (docs/model/scope.md).</summary>
    private static readonly string[] UnionRules = ["FP0403", "FP0404", "FP0501", "FP0502", "FP0503"];

    [TestMethod]
    public void Functional_UsesFunctionalCategoryErrorSeverityAndEnabledByDefault()
    {
        var descriptor = FpDescriptors.Functional("FP0000", "Title", "Message");

        Assert.AreEqual("FP0000", descriptor.Id);
        Assert.AreEqual("Functional", descriptor.Category);
        Assert.AreEqual(DiagnosticSeverity.Error, descriptor.DefaultSeverity);
        Assert.IsTrue(descriptor.IsEnabledByDefault);
        Assert.IsEmpty(descriptor.CustomTags);
    }

    [TestMethod]
    public void Functional_WithTags_KeepsTheTags()
    {
        var descriptor = FpDescriptors.Functional("FP0000", "Title", "Message", WellKnownDiagnosticTags.NotConfigurable);

        Assert.AreEqual("Functional", descriptor.Category);
        Assert.AreEqual(DiagnosticSeverity.Error, descriptor.DefaultSeverity);
        Assert.AreEqual(WellKnownDiagnosticTags.NotConfigurable, Assert.ContainsSingle(descriptor.CustomTags));
    }

    [TestMethod]
    public void Unions_UsesUnionsCategoryWarningSeverityAndEnabledByDefault()
    {
        var descriptor = FpDescriptors.Unions("FP0000", "Title", "Message");

        Assert.AreEqual("FP0000", descriptor.Id);
        Assert.AreEqual("Unions", descriptor.Category);
        Assert.AreEqual(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
        Assert.IsTrue(descriptor.IsEnabledByDefault);
        Assert.IsEmpty(descriptor.CustomTags);
    }

    /// <summary>
    ///     The union rules report on install in code that nobody marked and start as warnings; every other rule runs
    ///     because of the attribute, and a finding fails the build.
    /// </summary>
    [TestMethod]
    public void EveryRule_HasTheCategoryAndSeverityOfWhereItApplies()
    {
        var descriptors = typeof(FpDescriptors).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(type))
            .SelectMany(type => ((DiagnosticAnalyzer)Activator.CreateInstance(type)!).SupportedDiagnostics)
            .OrderBy(descriptor => descriptor.Id, StringComparer.Ordinal)
            .ToArray();

        var ids = descriptors.Select(descriptor => descriptor.Id).ToArray();
        foreach (var rule in UnionRules)
            Assert.Contains(rule, ids);
        foreach (var descriptor in descriptors)
        {
            var union = UnionRules.Contains(descriptor.Id, StringComparer.Ordinal);
            Assert.AreEqual(union ? "Unions" : "Functional", descriptor.Category, descriptor.Id);
            Assert.AreEqual(union ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error, descriptor.DefaultSeverity,
                descriptor.Id);
        }
    }
}
