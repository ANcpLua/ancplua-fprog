using System.Threading.Tasks;
using ancplua_fprog.Tests.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests.Rules;

[TestClass]
public sealed class Fp0901Tests(TestContext testContext)
{
    [TestMethod]
    public Task FP0901_PragmaNamingRuleOverCoreCode_Reports()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable {|FP0901:FP0302|}
                               public static int Each(int total, int parts) => total / parts;
                           #pragma warning restore FP0302
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaNamingSeveralIds_Reports()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable CS0618, {|FP0901:FP0302|}, IDE0060, {|FP0901:FP0301|}
                               public static int Each(int total, int parts) => total / parts;
                           #pragma warning restore CS0618, FP0302, IDE0060, FP0301
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_BarePragmaOverCoreCode_Reports()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning {|FP0901:disable|}
                               public static int Each(int total, int parts) => total / parts;
                           #pragma warning restore
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaWithoutRestoreReachesLaterCoreType_Reports()
    {
        return VerifyAsync("""
                           #pragma warning disable {|FP0901:FP0803|}
                           public sealed class Shell : ICounter
                           {
                               public int Get() => 1;
                           }

                           [Fprog.FunctionalCore]
                           public interface ICounter
                           {
                               int Get();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_RestoreOfAnotherRuleLeavesRegionOpen_Reports()
    {
        return VerifyAsync("""
                           #pragma warning disable {|FP0901:FP0302|}
                           public static class Shell
                           {
                               public static int Half(int value) => value / 2;
                           }
                           #pragma warning restore FP0301

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_BarePragmaRestoredForOneRuleOnly_Reports()
    {
        return VerifyAsync("""
                           #pragma warning {|FP0901:disable|}
                           public static class Shell
                           {
                               public static int Half(int value) => value / 2;
                           }
                           #pragma warning restore FP0302

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaRegionWithoutCoreCode_NoReport()
    {
        return VerifyAsync("""
                           #pragma warning disable FP0803
                           public sealed class Shell : ICounter
                           {
                               public int Get() => 1;
                           }
                           #pragma warning restore FP0803

                           #pragma warning disable
                           public static class Tools
                           {
                               public static int Half(int value) => value / 2;
                           }
                           #pragma warning restore

                           [Fprog.FunctionalCore]
                           public interface ICounter
                           {
                               int Get();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaWithoutCodeBeforeRestore_NoReport()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable FP0302
                               // Nothing but a comment until the restore.
                           #pragma warning restore FP0302
                               public static int Twice(int value) => value * 2;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaNamingOtherIds_NoReport()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable CS0618, IDE0060, CA1822, 0168
                               public static int Each(int total, int parts) => parts != 0 ? total / parts : 0;
                           #pragma warning restore CS0618, IDE0060, CA1822, 0168
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_LowercaseRuleNameSwitchesNothingOff_NoReport()
    {
        // The compiler matches pragma ids case-sensitively: fp0302 leaves FP0302 switched on.
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable fp0302
                               public static int Each(int total, int parts) => parts != 0 ? total / parts : 0;
                           #pragma warning restore fp0302
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaInInactiveRegion_NoReport()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #if NEVER_DEFINED
                           #pragma warning disable FP0302
                           #endif
                               public static int Each(int total, int parts) => parts != 0 ? total / parts : 0;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaOutsideCore_NoReport()
    {
        return VerifyAsync("""
                           #pragma warning disable FP0501
                           public static class Shell
                           {
                               public static int Half(int value) => value / 2;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaInNestedCoreTypeOfShellType_Reports()
    {
        return VerifyAsync("""
                           public static class Shell
                           {
                           #pragma warning disable FP0302
                               public static int Half(int value) => value / 2;
                           #pragma warning restore FP0302

                               [Fprog.FunctionalCore]
                               public static class Rules
                               {
                           #pragma warning disable {|FP0901:FP0302|}
                                   public static int Each(int total, int parts) => total / parts;
                           #pragma warning restore FP0302
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaUnderAssemblyCore_Reports()
    {
        return VerifyAsync("""
                           [assembly: Fprog.FunctionalCore]

                           public enum Kind
                           {
                           #pragma warning disable {|FP0901:FP0101|}
                               First,
                           }

                           public delegate int Pick(int value);
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaInTopLevelStatementsUnderAssemblyCore_Reports()
    {
        return VerifyAsync("""
                           [assembly: Fprog.FunctionalCore]

                           {|CS8805:int parts = 0;|}
                           #pragma warning disable {|FP0901:FP0302|}
                           System.Console.WriteLine(10 / parts);
                           """);
    }

    [TestMethod]
    public Task FP0901_PragmaNamingItselfStays_Reports()
    {
        return VerifyAsync("""
                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable {|FP0901:FP0901|}
                           #pragma warning disable {|FP0901:FP0302|}
                               public static int Each(int total, int parts) => total / parts;
                           #pragma warning restore FP0302
                           #pragma warning restore FP0901
                           }
                           """);
    }

    [TestMethod]
    [DataRow("[*.cs]\ndotnet_diagnostic.FP0901.severity = none")]
    [DataRow("[*.cs]\ndotnet_analyzer_diagnostic.category-Functional.severity = none")]
    [DataRow("is_global = true\ndotnet_diagnostic.FP0901.severity = none")]
    [DataRow("is_global = true\ndotnet_analyzer_diagnostic.category-Functional.severity = none")]
    public Task FP0901_SeverityNoneInAnalyzerConfig_Reports(string analyzerConfig)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0901", """
            [Fprog.FunctionalCore]
            public static class Sharing
            {
            #pragma warning disable {|FP0901:FP0302|}
                public static int Each(int total, int parts) => total / parts;
            }
            """, analyzerConfig, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_PragmaWithReferencedMarker_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleWithReferencedAssemblyAsync("FP0901", """
            [Fprog.FunctionalCore]
            public static class Sharing
            {
            #pragma warning disable {|FP0901:FP0302|}
                public static int Each(int total, int parts) => total / parts;
            #pragma warning restore FP0302

                [System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0301")]
                public static int Positive(int value) => value;
            }
            """, ReferencedAssemblySources.CoreTypes, testContext.CancellationToken,
            Unlocated("'[SuppressMessage]' at /0/Test0.cs(8,6)", "FP0301"));
    }

    [TestMethod]
    public Task FP0901_SuppressMessageOnCoreType_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           [SuppressMessage("Functional", "FP0401")]
                           public class Open;
                           """, Unlocated("'[SuppressMessage]' at /0/Test0.cs(4,2)", "FP0401"));
    }

    [TestMethod]
    public Task FP0901_SuppressMessageOnMemberOfCoreType_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           public static class Checks
                           {
                               [SuppressMessage("Functional", "FP0301")]
                               public static int Positive(int value) => value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
                           }
                           """, Unlocated("'[SuppressMessage]' at /0/Test0.cs(7,6)", "FP0301"));
    }

    [TestMethod]
    public Task FP0901_UnconditionalSuppressMessageOnCoreType_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           [UnconditionalSuppressMessage("Functional", "FP0401")]
                           public class Open;
                           """, Unlocated("'[UnconditionalSuppressMessage]' at /0/Test0.cs(4,2)", "FP0401"));
    }

    [TestMethod]
    public Task FP0901_UnconditionalSuppressMessageOnMemberOfCoreType_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           public static class Checks
                           {
                               [UnconditionalSuppressMessage("Functional", "FP0301")]
                               public static int Positive(int value) => value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
                           }
                           """, Unlocated("'[UnconditionalSuppressMessage]' at /0/Test0.cs(7,6)", "FP0301"));
    }

    [TestMethod]
    public Task FP0901_SuppressMessageAtAssemblyLevel_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Functional", "FP0302")]

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """, Unlocated("'[assembly: SuppressMessage]' at /0/Test0.cs(3,12)", "FP0302"));
    }

    [TestMethod]
    public Task FP0901_UnconditionalSuppressMessageAtAssemblyLevel_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: UnconditionalSuppressMessage("Functional", "FP0302")]

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """, Unlocated("'[assembly: UnconditionalSuppressMessage]' at /0/Test0.cs(3,12)", "FP0302"));
    }

    [TestMethod]
    public Task FP0901_SuppressMessageAtModuleLevel_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [module: SuppressMessage("Functional", "FP0302", Scope = "module")]

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """, Unlocated("'[module: SuppressMessage]' at /0/Test0.cs(3,10)", "FP0302"));
    }

    [TestMethod]
    public Task FP0901_CheckIdWithTitle_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               [SuppressMessage("Functional", "FP0302:Use total operations in the functional core", Justification = "<Pending>")]
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """, Unlocated("'[SuppressMessage]' at /0/Test0.cs(6,6)", "FP0302"));
    }

    [TestMethod]
    public Task FP0901_AliasNamedArgumentsAndConstant_Reports()
    {
        return VerifyAsync("""
                           using Quiet = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               private const string Rule = "FP03" + "02";

                               [Quiet(checkId: Rule, category: "Functional")]
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """, Unlocated("'[SuppressMessage]' at /0/Test0.cs(8,6)", "FP0302"));
    }

    [TestMethod]
    public Task FP0901_SuppressMessageOnPartsOfACoreMember_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           public sealed class Account
                           {
                               public int Balance
                               {
                                   [SuppressMessage("Functional", "FP0301")]
                                   get => throw new InvalidOperationException();
                               }

                               public static int Run([SuppressMessage("Functional", "FP0103")] ref int value)
                               {
                                   [SuppressMessage("Functional", "FP0301")]
                                   static int Fail() => throw new InvalidOperationException();

                                   Func<int> later = [SuppressMessage("Functional", "FP0301")] () => Fail();
                                   return later() + value;
                               }
                           }
                           """,
            Unlocated("'[SuppressMessage]' at /0/Test0.cs(9,10)", "FP0301"),
            Unlocated("'[SuppressMessage]' at /0/Test0.cs(13,28)", "FP0103"),
            Unlocated("'[SuppressMessage]' at /0/Test0.cs(15,10)", "FP0301"),
            Unlocated("'[SuppressMessage]' at /0/Test0.cs(18,28)", "FP0301"));
    }

    [TestMethod]
    public Task FP0901_SuppressMessageNamingOtherIds_NoReport()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Performance", "CA1822")]
                           [assembly: SuppressMessage("Functional", "fp0302")]

                           [Fprog.FunctionalCore]
                           [SuppressMessage("Style", "IDE0060:Remove unused parameter")]
                           public static class Sharing
                           {
                               [SuppressMessage("Functional", "FP03")]
                               [SuppressMessage("Functional", "FPX0302")]
                               public static int Each(int total, int parts) => parts != 0 ? total / parts : 0;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_UnconditionalSuppressMessageNamingOtherIds_NoReport()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: UnconditionalSuppressMessage("Trimming", "IL2026")]

                           [Fprog.FunctionalCore]
                           [UnconditionalSuppressMessage("AOT", "IL3050")]
                           public static class Sharing
                           {
                               [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with RequiresUnreferencedCode")]
                               public static int Each(int total, int parts) => parts != 0 ? total / parts : 0;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_SuppressMessageOutsideCore_NoReport()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [SuppressMessage("Functional", "FP0803")]
                           public sealed class Shell : ICounter
                           {
                               [SuppressMessage("Unions", "FP0501")]
                               public int Get() => 1;
                           }

                           [Fprog.FunctionalCore]
                           public interface ICounter
                           {
                               int Get();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_AssemblySuppressionWithoutCoreTypes_NoReport()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Unions", "FP0501")]

                           public static class Shell
                           {
                               public static int Half(int value) => value / 2;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_AssemblySuppressionTargetingCoreMember_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Functional", "FP0301", Scope = "member", Target = "~M:Domain.Checks.Positive(System.Int32)~System.Int32")]

                           namespace Domain
                           {
                               [Fprog.FunctionalCore]
                               public static class Checks
                               {
                                   public static int Positive(int value) => value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
                               }
                           }
                           """, Unlocated("'[assembly: SuppressMessage]' at /0/Test0.cs(4,12)", "FP0301"));
    }

    [TestMethod]
    public Task FP0901_AssemblySuppressionTargetingTypeOrNamespaceWithCore_Reports()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "Type", Target = "~T:Domain.Shell")]
                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "namespaceanddescendants", Target = "~N:Domain")]
                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "member", Target = "Domain.Shell+Rules.#Each(System.Int32,System.Int32)")]
                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "member", Target = "~T:Domain.Shell")]

                           namespace Domain
                           {
                               public static class Shell
                               {
                                   [Fprog.FunctionalCore]
                                   public static class Rules
                                   {
                                       public static int Each(int total, int parts) => total / parts;
                                   }
                               }
                           }
                           """,
            Unlocated("'[assembly: SuppressMessage]' at /0/Test0.cs(3,12)", "FP0302"),
            Unlocated("'[assembly: SuppressMessage]' at /0/Test0.cs(4,12)", "FP0302"),
            Unlocated("'[assembly: SuppressMessage]' at /0/Test0.cs(5,12)", "FP0302"),
            Unlocated("'[assembly: SuppressMessage]' at /0/Test0.cs(6,12)", "FP0302"));
    }

    [TestMethod]
    public Task FP0901_AssemblySuppressionTargetingShellCode_NoReport()
    {
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Functional", "FP0803", Scope = "type", Target = "~T:Domain.Shell")]
                           [assembly: SuppressMessage("Functional", "FP0501", Scope = "member", Target = "~M:Domain.Shell.Get")]
                           [assembly: SuppressMessage("Functional", "FP0501", Scope = "namespaceanddescendants", Target = "~N:Tools")]

                           namespace Domain
                           {
                               public sealed class Shell : ICounter
                               {
                                   public int Get() => 1;
                               }

                               [Fprog.FunctionalCore]
                               public interface ICounter
                               {
                                   int Get();
                               }
                           }

                           namespace Tools
                           {
                               public static class Helpers;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_AssemblySuppressionThatSuppressesNothing_NoReport()
    {
        // As CompilerSwitchTests pins for Roslyn 5.12.0: a scope without a target, a target without a scope, a target
        // under the scope module or an unknown one, and a target that names nothing leave every diagnostic in place.
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "type")]
                           [assembly: SuppressMessage("Functional", "FP0302", Target = "~T:Sharing")]
                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "module", Target = "~T:Sharing")]
                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "everything", Target = "~T:Sharing")]
                           [assembly: SuppressMessage("Functional", "FP0302", Scope = "member", Target = "~M:Sharing.Missing")]

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                               public static int Each(int total, int parts) => parts != 0 ? total / parts : 0;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_SuppressMessageOfItselfOnCoreType_Reports()
    {
        // The type-level attribute removes the pragma's finding, which has a location inside the type. The attribute's
        // own finding has no location, so it stays.
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [Fprog.FunctionalCore]
                           [SuppressMessage("Functional", "FP0901")]
                           public static class Sharing
                           {
                           #pragma warning disable FP0302
                               public static int Each(int total, int parts) => total / parts;
                           }
                           """, Unlocated("'[SuppressMessage]' at /0/Test0.cs(4,2)", "FP0901"));
    }

    [TestMethod]
    public Task FP0901_AssemblySuppressionOfItselfSilencesTheRule_NoReport()
    {
        // The open exit (CLAUDE.md, "Boundaries"): a suppression of FP0901 for the whole compilation also removes the
        // findings without a location, its own among them. The README gives the CI check for it.
        return VerifyAsync("""
                           using System.Diagnostics.CodeAnalysis;

                           [assembly: SuppressMessage("Functional", "FP0901")]

                           [Fprog.FunctionalCore]
                           public static class Sharing
                           {
                           #pragma warning disable FP0302
                               public static int Each(int total, int parts) => total / parts;

                               [SuppressMessage("Functional", "FP0301")]
                               public static int Positive(int value) => value;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnCoreType_Reports()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           [{|FP0901:GeneratedCode("hand-written", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               public static int Each(int total, int people) => total / people;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnCoreTypeMessage_Reports()
    {
        return VerifyAsync("""
                           using Gen = System.CodeDom.Compiler.GeneratedCodeAttribute;

                           [Gen("hand-written", "1.0")]
                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               public static int Each(int total, int people) => total / people;
                           }
                           """,
            new DiagnosticResult("FP0901", DiagnosticSeverity.Error)
                .WithSpan(3, 2, 3, 28)
                .WithMessage(
                    "'[GeneratedCode]' on 'Shares' switches off every rule in the functional core; remove the attribute, then change the code as the findings say"));
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnCoreUnion_Reports()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           public readonly record struct Cat;
                           public readonly record struct Dog;

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public union Pet(Cat, Dog)
                           {
                               public static int Each(int total, int people) => total / people;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnCoreMembersAndNestedType_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.CodeDom.Compiler;

                           [Fprog.FunctionalCore]
                           public sealed class Shares
                           {
                               [{|FP0901:GeneratedCode("tool", "1.0")|}]
                               public Shares() { }

                               [{|FP0901:GeneratedCode("tool", "1.0")|}]
                               public static readonly int BaseShare = 10;

                               [{|FP0901:GeneratedCode("tool", "1.0")|}]
                               public static int Each(int total, int people) => total / people;

                               public static int Value
                               {
                                   [{|FP0901:GeneratedCode("tool", "1.0")|}]
                                   get => BaseShare;
                               }

                               public static event Action? Changed
                               {
                                   [{|FP0901:GeneratedCode("tool", "1.0")|}]
                                   add { }
                                   remove { }
                               }

                               public static class Deep
                               {
                                   [{|FP0901:GeneratedCode("tool", "1.0")|}]
                                   public static class Nested
                                   {
                                       public static int Twice(int value) => value * 2;
                                   }
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnEnclosingTypeOfCoreType_Reports()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           public static class Outer
                           {
                               public static class Middle
                               {
                                   [Fprog.FunctionalCore]
                                   public static class Shares
                                   {
                                       public static int Each(int total, int people) => total / people;
                                   }
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnCoreTypeUnderGeneratedCodeFalse_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              using System.CodeDom.Compiler;

                              [{|FP0901:GeneratedCode("tool", "1.0")|}]
                              [Fprog.FunctionalCore]
                              public static class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """)
            ], "root = true\n\n[*.cs]\ngenerated_code = false\n", testContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("{|FP0901:// <auto-generated/>|}\n")]
    [DataRow("{|FP0901:/* <autogenerated> */|}\n")]
    [DataRow("#nullable enable\n{|FP0901:// <auto-generated/>|}\n")]
    [DataRow("//------------------------------------------------------------------------------\n{|FP0901:// <auto-generated>|}\n//     This code was generated by a tool.\n// </auto-generated>\n//------------------------------------------------------------------------------\n")]
    public Task FP0901_AutoGeneratedHeaderOverCoreType_Reports(string header)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", header + """
                                       [Fprog.FunctionalCore]
                                       public static class Shares
                                       {
                                           public static int Each(int total, int people) => total / people;
                                       }
                                       """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_AutoGeneratedHeaderOverNestedCoreTypeInShellType_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              // <auto-generated/>
                              public static class Shell
                              {
                                  [Fprog.FunctionalCore]
                                  public static class Shares
                                  {
                                      public static int Each(int total, int people) => total / people;
                                  }
                              }
                              """)
            ], null, testContext.CancellationToken,
            new DiagnosticResult("FP0901", DiagnosticSeverity.Error)
                .WithSpan("/0/Shares.cs", 1, 1, 1, 21)
                .WithMessage(
                    "The '<auto-generated>' comment of 'Shares.cs' switches off every rule in the functional core; remove the comment, then change the code as the findings say, or, when a tool writes the file, set generated_code = true for it in .editorconfig, where the owner sees it"));
    }

    [TestMethod]
    [DataRow("Shares.g.cs")]
    [DataRow("TemporaryGeneratedFile_Shares.cs")]
    public Task FP0901_GeneratedFileNameOverCoreType_Reports(string fileName)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                (fileName, """
                           {|FP0901:[|}Fprog.FunctionalCore]
                           public static class Shares
                           {
                               public static int Each(int total, int people) => total / people;
                           }
                           """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedFileNameMessage_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.designer.cs", """
                                       [Fprog.FunctionalCore]
                                       public static class Shares
                                       {
                                           public static int Each(int total, int people) => total / people;
                                       }
                                       """)
            ], null, testContext.CancellationToken,
            new DiagnosticResult("FP0901", DiagnosticSeverity.Error)
                .WithSpan("/0/Shares.designer.cs", 1, 1, 1, 2)
                .WithMessage(
                    "The file name 'Shares.designer.cs' switches off every rule in the functional core; rename the file, then change the code as the findings say, or, when a tool writes the file, set generated_code = true for it in .editorconfig, where the owner sees it"));
    }

    [TestMethod]
    public Task FP0901_AutoGeneratedHeaderAndGeneratedFileNameTogether_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.g.cs", """
                                {|FP0901:// <auto-generated/>|}
                                {|FP0901:[|}Fprog.FunctionalCore]
                                public static class Shares
                                {
                                    public static int Each(int total, int people) => total / people;
                                }
                                """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("root = true\n\n[*.cs]\ngenerated_code = true\n")]
    [DataRow("is_global = true\n\n[/0/Shares.g.cs]\ngenerated_code = true\n")]
    public Task FP0901_GeneratedCodeOptionTrue_NoReport(string analyzerConfig)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.g.cs", """
                                // <auto-generated/>
                                using System.CodeDom.Compiler;

                                [GeneratedCode("tool", "1.0")]
                                [Fprog.FunctionalCore]
                                public static class Shares
                                {
                                    public static int Each(int total, int people) => total / people;
                                }
                                """)
            ], analyzerConfig, testContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("Shares.cs", "// <auto-generated/>\n")]
    [DataRow("Shares.g.cs", "")]
    public Task FP0901_GeneratedCodeOptionFalseWithHeaderOrName_NoReport(string fileName, string header)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                (fileName, header + """
                                    [Fprog.FunctionalCore]
                                    public static class Shares
                                    {
                                        public static int Each(int total, int people) => total / people;
                                    }
                                    """)
            ], "root = true\n\n[*.cs]\ngenerated_code = false\n", testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratorOutputPartialPartAndSuppressions_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  public static int Twice(int value) => value * 2;
                              }
                              """),
                ("Shares.g.cs", """
                                // <auto-generated/>
                                #pragma warning disable
                                using System.CodeDom.Compiler;
                                using System.Diagnostics.CodeAnalysis;

                                [GeneratedCode("generator", "1.0")]
                                public static partial class Shares
                                {
                                    [GeneratedCode("generator", "1.0")]
                                    [SuppressMessage("Functional", "FP0302")]
                                    public static int Each(int total, int people) => total / people;
                                }
                                """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_SuppressMessageInsideGeneratedCodeMember_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  public static int Twice(int value) => value * 2;
                              }
                              """),
                ("Shares.Part.cs", """
                                   using System.CodeDom.Compiler;
                                   using System.Diagnostics.CodeAnalysis;

                                   public static partial class Shares
                                   {
                                       [GeneratedCode("generator", "1.0")]
                                       [SuppressMessage("Functional", "FP0302")]
                                       public static int Each(int total, int people) => total / people;
                                   }
                                   """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnCoreTypeKinds_Reports()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public readonly struct Money(decimal Amount);

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public sealed record Order(int Id);

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public interface ICounter
                           {
                               int Get();
                           }

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public enum Kind { First }

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public delegate int Pick(int value);
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnSiblingMemberOfShellType_NoReport()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           public static class Shell
                           {
                               [GeneratedCode("tool", "1.0")]
                               public static int Helper(int value) => value * 2;

                               [Fprog.FunctionalCore]
                               public static class Shares
                               {
                                   public static int Each(int total, int people) => people != 0 ? total / people : 0;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_SuppressMessageInsideGeneratedCodeCoreType_Reports()
    {
        // R1 reports [GeneratedCode]; N4 leaves [SuppressMessage] inside a [GeneratedCode] declaration unreported.
        return VerifyAsync("""
                           using System.CodeDom.Compiler;
                           using System.Diagnostics.CodeAnalysis;

                           [{|FP0901:GeneratedCode("tool", "1.0")|}]
                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               [SuppressMessage("Functional", "FP0302")]
                               public static int Each(int total, int people) => total / people;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedMarksUnderAssemblyCoreAlone_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("AssemblyInfo.cs", "[assembly: Fprog.FunctionalCore]\n"),
                ("Shares.g.cs", """
                                // <auto-generated/>
                                using System.CodeDom.Compiler;

                                [GeneratedCode("tool", "1.0")]
                                public static class Shares
                                {
                                    public static int Each(int total, int people) => total / people;
                                }
                                """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeWithMemberTarget_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.CodeDom.Compiler;

                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               [property: {|FP0901:GeneratedCode("tool", "1.0")|}]
                               public static int Value { get; } = 1;

                               [event: {|FP0901:GeneratedCode("tool", "1.0")|}]
                               public static event Action? Changed;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnPositionalProperty_Reports()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;
                           using System.Collections.Generic;

                           [Fprog.FunctionalCore]
                           public sealed record Basket([property: GeneratedCode("tool", "1.0")] List<int> Items);
                           """,
            new DiagnosticResult("FP0901", DiagnosticSeverity.Error)
                .WithSpan(5, 40, 5, 68)
                .WithMessage(
                    "'[GeneratedCode]' on 'Items' switches off every rule in the functional core; remove the attribute, then change the code as the findings say"));
    }

    [TestMethod]
    [DataRow("assembly", "'[GeneratedCode]' on the assembly switches off every rule in the functional core; remove the attribute, then change the code as the findings say")]
    [DataRow("module", "'[GeneratedCode]' on the module switches off every rule in the functional core; remove the attribute, then change the code as the findings say")]
    public Task FP0901_GeneratedCodeOnAssemblyOrModuleNextToCoreType_Reports(string target, string message)
    {
        var attribute = "GeneratedCode(\"tool\", \"1.0\")";
        var startColumn = target.Length + 4;
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Info.cs", "using System.CodeDom.Compiler;\n\n[" + target + ": " + attribute + "]\n"),
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """)
            ], null, testContext.CancellationToken,
            new DiagnosticResult("FP0901", DiagnosticSeverity.Error)
                .WithSpan("/0/Info.cs", 3, startColumn, 3, startColumn + attribute.Length)
                .WithMessage(message));
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnAssemblyInGeneratedConfigFile_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Info.cs", """
                            using System.CodeDom.Compiler;

                            [assembly: GeneratedCode("tool", "1.0")]
                            """),
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """)
            ], "root = true\n\n[Info.cs]\ngenerated_code = true\n", testContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("assembly")]
    [DataRow("module")]
    public Task FP0901_GeneratedCodeOnAssemblyOrModuleWithAssemblyCoreAlone_NoReport(string target)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Info.cs", "[assembly: Fprog.FunctionalCore]\n[" + target
                            + ": System.CodeDom.Compiler.GeneratedCode(\"tool\", \"1.0\")]\n"),
                ("Shares.cs", """
                              public static class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("assembly")]
    [DataRow("module")]
    public Task FP0901_GeneratedCodeOnAssemblyOrModuleWithoutCoreType_NoReport(string target)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Info.cs", "[" + target + ": System.CodeDom.Compiler.GeneratedCode(\"tool\", \"1.0\")]\n"),
                ("Shell.cs", """
                             public static class Shell
                             {
                                 public static int Each(int total, int people) => total / people;
                             }
                             """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnBackingField_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.CodeDom.Compiler;
                           using System.Collections.Generic;

                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               [field: GeneratedCode("tool", "1.0")]
                               public static List<int> Items { get; } = [];

                               [field: GeneratedCode("tool", "1.0")]
                               public static event Action? Changed;
                           }

                           [Fprog.FunctionalCore]
                           public sealed record Basket([field: GeneratedCode("tool", "1.0")] List<int> Items);
                           """);
    }

    [TestMethod]
    [DataRow("class")]
    [DataRow("record")]
    public Task FP0901_GeneratedCodeOnPrimaryConstructor_NoReport(string kind)
    {
        return VerifyAsync($$"""
                             using System.CodeDom.Compiler;

                             [Fprog.FunctionalCore]
                             [method: GeneratedCode("tool", "1.0")]
                             public sealed {{kind}} Shares(int People)
                             {
                                 public int Each(int total) => People != 0 ? total / People : 0;
                             }
                             """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnForeignTarget_NoReport()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               [method: GeneratedCode("tool", "1.0")]
                               public static int Value => 1;

                               [type: GeneratedCode("tool", "1.0")]
                               public static int Each(int total, int people) => people != 0 ? total / people : 0;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnParamTargetOrPositionalParameter_NoReport()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;
                           using System.Collections.Generic;

                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               public static int Each([param: GeneratedCode("tool", "1.0")] int total, int people)
                                   => people != 0 ? total / people : 0;
                           }

                           [Fprog.FunctionalCore]
                           public sealed record Basket(
                               [param: GeneratedCode("tool", "1.0")] List<int> Items,
                               [GeneratedCode("tool", "1.0")] int Limit);
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnPositionalPropertyOfShellRecordWithNestedCoreType_NoReport()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           public sealed record Shell([property: GeneratedCode("tool", "1.0")] int Count)
                           {
                               [Fprog.FunctionalCore]
                               public static class Shares
                               {
                                   public static int Twice(int value) => value * 2;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnParameterReturnLocalFunctionOrLambda_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.CodeDom.Compiler;

                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                               [return: GeneratedCode("tool", "1.0")]
                               public static int Each([GeneratedCode("tool", "1.0")] int total, int people)
                               {
                                   [GeneratedCode("tool", "1.0")]
                                   int Share() => people != 0 ? total / people : 0;

                                   Func<int, int> twice = [GeneratedCode("tool", "1.0")] (int value) => value * 2;
                                   return twice(Share());
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeFromAnotherNamespace_NoReport()
    {
        return VerifyAsync("""
                           namespace Tool
                           {
                               public sealed class GeneratedCodeAttribute(string tool, string version) : System.Attribute;
                           }

                           namespace Domain
                           {
                               using Tool;

                               [GeneratedCode("tool", "1.0")]
                               [Fprog.FunctionalCore]
                               public static class Shares
                               {
                                   public static int Each(int total, int people) => people != 0 ? total / people : 0;
                               }
                           }
                           """);
    }

    [TestMethod]
    [DataRow("Shares.cs", "/// <auto-generated/>\n")]
    [DataRow("Shares.cs", "using System;\n// <auto-generated/>\n")]
    [DataRow("Shares.cs", "// <Auto-Generated>\n")]
    [DataRow("Shares.cs", "// auto-generated\n")]
    [DataRow("Shares.gen.cs", "")]
    public Task FP0901_NonGeneratedHeaderOrFileName_NoReport(string fileName, string prefix)
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                (fileName, prefix + """
                                    [Fprog.FunctionalCore]
                                    public static class Shares
                                    {
                                        public static int Each(int total, int people) => people != 0 ? total / people : 0;
                                    }
                                    """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_PragmaInLeadingTriviaOfGeneratedCodeMember_Reports()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           [Fprog.FunctionalCore]
                           public static class Shares
                           {
                           #pragma warning disable {|FP0901:FP0302|}
                               [{|FP0901:GeneratedCode("tool", "1.0")|}]
                               public static int Each(int total, int people) => total / people;
                           #pragma warning restore FP0302
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnTwoPartCoreType_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              using System.CodeDom.Compiler;

                              [GeneratedCode("tool", "1.0")]
                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """),
                ("Shares.Part.cs", """
                                   public static partial class Shares
                                   {
                                   }
                                   """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnTwoPartEnclosingType_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Outer.cs", """
                             using System.CodeDom.Compiler;

                             [GeneratedCode("tool", "1.0")]
                             public static partial class Outer
                             {
                                 [Fprog.FunctionalCore]
                                 public static class Shares
                                 {
                                     public static int Each(int total, int people) => total / people;
                                 }
                             }
                             """),
                ("Outer.Part.cs", """
                                  public static partial class Outer
                                  {
                                  }
                                  """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnEnclosingTypeBlockedByNestedTwoPartType_NoReport()
    {
        return VerifyAsync("""
                           using System.CodeDom.Compiler;

                           [GeneratedCode("tool", "1.0")]
                           public static class Outer
                           {
                               [Fprog.FunctionalCore]
                               public static partial class Shares
                               {
                                   public static int Each(int total, int people) => total / people;
                               }

                               public static partial class Shares
                               {
                               }

                               public static partial class Middle
                               {
                                   [Fprog.FunctionalCore]
                                   public static class Nested
                                   {
                                       public static int Twice(int value) => value * 2;
                                   }
                               }

                               public static partial class Middle
                               {
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnAssemblyWhenEveryCoreTypeHasTwoParts_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Info.cs", "[assembly: System.CodeDom.Compiler.GeneratedCode(\"tool\", \"1.0\")]\n"),
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """),
                ("Shares.Part.cs", """
                                   public static partial class Shares
                                   {
                                   }
                                   """),
                ("Outer.cs", """
                             public static partial class Outer
                             {
                                 [Fprog.FunctionalCore]
                                 public static class Nested
                                 {
                                     public static int Twice(int value) => value * 2;
                                 }
                             }
                             """),
                ("Outer.Part.cs", """
                                  public static partial class Outer
                                  {
                                  }
                                  """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnMemberOfTwoPartCoreType_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              using System.CodeDom.Compiler;

                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  [{|FP0901:GeneratedCode("tool", "1.0")|}]
                                  public static int Each(int total, int people) => total / people;
                              }
                              """),
                ("Shares.Part.cs", """
                                   public static partial class Shares
                                   {
                                   }
                                   """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("[{|FP0901:GeneratedCode(\"tool\", \"1.0\")|}]", "")]
    [DataRow("", "[{|FP0901:GeneratedCode(\"tool\", \"1.0\")|}]")]
    public Task FP0901_GeneratedCodeOnEitherPartOfPartialMethod_Reports(string onDefinition, string onImplementation)
    {
        return VerifyAsync($$"""
                             using System.CodeDom.Compiler;

                             [Fprog.FunctionalCore]
                             public static partial class Shares
                             {
                                 {{onDefinition}}
                                 public static partial int Each(int total, int people);

                                 {{onImplementation}}
                                 public static partial int Each(int total, int people) => total / people;
                             }
                             """);
    }

    [TestMethod]
    public Task FP0901_GeneratedCodeOnModuleWhenOneCoreTypeHasOneDeclaration_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Info.cs", """
                            using System.CodeDom.Compiler;

                            [module: {|FP0901:GeneratedCode("tool", "1.0")|}]
                            """),
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  public static int Each(int total, int people) => total / people;
                              }
                              """),
                ("Shares.Part.cs", """
                                   public static partial class Shares
                                   {
                                   }
                                   """),
                ("Pricing.cs", """
                               [Fprog.FunctionalCore]
                               public static class Pricing
                               {
                                   public static int Each(int total, int people) => total / people;
                               }
                               """)
            ], null, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0901_PragmaInGeneratedCodePartialPartInUnmarkedFile_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleInFilesAsync("FP0901",
            [
                ("Shares.cs", """
                              [Fprog.FunctionalCore]
                              public static partial class Shares
                              {
                                  public static int Twice(int value) => value * 2;
                              }
                              """),
                ("Shares.Part.cs", """
                                   using System.CodeDom.Compiler;

                                   [GeneratedCode("tool", "1.0")]
                                   public static partial class Shares
                                   {
                                   #pragma warning disable {|FP0901:FP0302|}
                                       public static int Each(int total, int people) => total / people;
                                   #pragma warning restore FP0302
                                   }
                                   """)
            ], null, testContext.CancellationToken);
    }

    private static DiagnosticResult Unlocated(string where, string id)
    {
        return new DiagnosticResult("FP0901", DiagnosticSeverity.Error)
            .WithNoLocation()
            .WithArguments(where, id,
                "remove it and change the code as the finding says: a rule is switched off in .editorconfig, where the owner sees it");
    }

    private Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0901", source, testContext.CancellationToken, expected);
    }
}
