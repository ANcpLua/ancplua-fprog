using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests;

/// <summary>
///     Pins how the compiler reads the switches in source that FP0901 reports (AGENTS.md, "FP0901: switches in
///     source"), measured with Roslyn 5.12.0 on 2026-12-01. Each test runs FP0301 or FP0302 under one switch: the
///     finding in the markup stays when the switch leaves the rule on, and no markup means the switch removed it.
/// </summary>
[TestClass]
public sealed class CompilerSwitchTests(TestContext testContext)
{
    [TestMethod]
    public Task PragmaRuleNameInLowercase_LeavesRuleOn()
    {
        return VerifyAsync("FP0302", """
                                     [Fprog.FunctionalCore]
                                     public static class Sharing
                                     {
                                     #pragma warning disable fp0302
                                         public static int Each(int total, int parts) => total {|FP0302:/|} parts;
                                     }
                                     """);
    }

    [TestMethod]
    public Task PragmaWarningEnable_LeavesRuleOff()
    {
        return VerifyAsync("FP0302", """
                                     [Fprog.FunctionalCore]
                                     public static class Sharing
                                     {
                                     #pragma warning disable FP0302
                                     #pragma warning enable FP0302
                                         public static int Each(int total, int parts) => total / parts;
                                     }
                                     """);
    }

    [TestMethod]
    public Task CheckIdWithTitle_SwitchesRuleOff()
    {
        return VerifyAsync("FP0301", """
                                     [Fprog.FunctionalCore]
                                     public static class Checks
                                     {
                                         [System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0301:Return failures as values in the functional core")]
                                         public static int Positive(int value) => value > 0 ? value : throw new System.Exception();
                                     }
                                     """);
    }

    [TestMethod]
    public Task CheckIdInLowercase_LeavesRuleOn()
    {
        return VerifyAsync("FP0301", """
                                     [Fprog.FunctionalCore]
                                     public static class Checks
                                     {
                                         [System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "fp0301")]
                                         public static int Positive(int value) => value > 0 ? value : {|FP0301:throw|} new System.Exception();
                                     }
                                     """);
    }

    [TestMethod]
    public Task SuppressMessageOnLambda_LeavesRuleOn()
    {
        return VerifyAsync("FP0301", """
                                     [Fprog.FunctionalCore]
                                     public static class Checks
                                     {
                                         public static System.Func<int, int> Positive()
                                             => [System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0301")] (int value)
                                                 => value > 0 ? value : {|FP0301:throw|} new System.Exception();
                                     }
                                     """);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(", Scope = \"module\"")]
    public Task AssemblySuppressionWithoutTarget_SwitchesRuleOffEverywhere(string scope)
    {
        return VerifyAsync("FP0301", $$"""
                                       [assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0301"{{scope}})]

                                       [Fprog.FunctionalCore]
                                       public static class Checks
                                       {
                                           public static int Positive(int value) => value > 0 ? value : throw new System.Exception();
                                       }
                                       """);
    }

    [TestMethod]
    [DataRow("Member", "~M:Domain.Shell.Rules.Positive(System.Int32)~System.Int32")]
    [DataRow("member", "Domain.Shell+Rules.#Positive(System.Int32)")]
    [DataRow("type", "~T:Domain.Shell")]
    [DataRow("member", "~T:Domain.Shell")]
    [DataRow("namespaceanddescendants", "~N:Domain")]
    public Task AssemblySuppressionWithScopeAndTarget_SwitchesRuleOff(string scope, string target)
    {
        return VerifyAsync("FP0301", $$"""
                                       [assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0301", Scope = "{{scope}}", Target = "{{target}}")]

                                       namespace Domain
                                       {
                                           public static class Shell
                                           {
                                               [Fprog.FunctionalCore]
                                               public static class Rules
                                               {
                                                   public static int Positive(int value) => value > 0 ? value : throw new System.Exception();
                                               }
                                           }
                                       }
                                       """);
    }

    [TestMethod]
    [DataRow("Scope = \"type\"")]
    [DataRow("Target = \"~T:Domain.Checks\"")]
    [DataRow("Scope = \"module\", Target = \"~T:Domain.Checks\"")]
    [DataRow("Scope = \"everything\", Target = \"~T:Domain.Checks\"")]
    [DataRow("Scope = \"namespace\", Target = \"Domain\"")]
    [DataRow("Target = \"\"")]
    public Task AssemblySuppressionThatAppliesNowhere_LeavesRuleOn(string arguments)
    {
        return VerifyAsync("FP0301", $$"""
                                       [assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0301", {{arguments}})]

                                       namespace Domain
                                       {
                                           [Fprog.FunctionalCore]
                                           public static class Checks
                                           {
                                               public static int Positive(int value) => value > 0 ? value : {|FP0301:throw|} new System.Exception();
                                           }
                                       }
                                       """);
    }

    private Task VerifyAsync(string ruleId, string source)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync(ruleId, source, testContext.CancellationToken);
    }
}
