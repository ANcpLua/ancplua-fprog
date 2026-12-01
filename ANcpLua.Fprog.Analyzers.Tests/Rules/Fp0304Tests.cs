using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests.Rules;

[TestClass]
public sealed class Fp0304Tests(TestContext testContext)
{
    private const string Order = """

                                 [Fprog.FunctionalCore]
                                 public sealed record Order(string Id, System.Collections.Immutable.ImmutableArray<decimal> Lines);
                                 """;

    [TestMethod]
    public Task FP0304_DefaultLiteral_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Orders
                           {
                               public static Order Empty() => new Order("none", {|FP0304:default|});
                               public static ImmutableArray<int> Returned() => {|FP0304:default|};

                               public static int Local()
                               {
                                   ImmutableArray<int> values = {|FP0304:default|};
                                   return values.IsDefault ? 0 : values.Length;
                               }
                           }
                           """ + Order);
    }

    [TestMethod]
    public Task FP0304_DefaultOfType_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Orders
                           {
                               public static Order Empty() => new Order("none", {|FP0304:default(ImmutableArray<decimal>)|});
                               public static ImmutableArray<string> Names() => {|FP0304:default(ImmutableArray<string>)|};
                           }
                           """ + Order);
    }

    [TestMethod]
    public Task FP0304_ParameterlessConstructor_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Orders
                           {
                               public static Order Empty() => new Order("none", {|FP0304:new ImmutableArray<decimal>()|});
                               public static ImmutableArray<int> Qualified() => {|FP0304:new System.Collections.Immutable.ImmutableArray<int>()|};
                           }
                           """ + Order);
    }

    [TestMethod]
    public Task FP0304_TargetTypedNew_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Orders
                           {
                               public static Order Empty() => new Order("none", {|FP0304:new()|});

                               public static int Local()
                               {
                                   ImmutableArray<int> values = {|FP0304:new()|};
                                   return values.IsDefaultOrEmpty ? 0 : 1;
                               }
                           }
                           """ + Order);
    }

    [TestMethod]
    public Task FP0304_ParameterDefaultValue_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Orders
                           {
                               public static Order Make(ImmutableArray<decimal> lines = {|FP0304:default|}) => new Order("none", lines);
                               public static int Count(ImmutableArray<int> values = {|FP0304:default(ImmutableArray<int>)|}) => values.IsDefault ? 0 : values.Length;
                               public static int Size(ImmutableArray<int> values = {|FP0304:new()|}) => values.IsDefault ? 0 : values.Length;

                               public static Order Called() => Make();
                           }
                           """ + Order);
    }

    [TestMethod]
    public Task FP0304_FieldPropertySwitchAndComparison_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public sealed class Basket
                           {
                               private readonly ImmutableArray<int> counts = {|FP0304:default|};
                               public ImmutableArray<string> Names { get; } = {|FP0304:default|};

                               public ImmutableArray<int> Pick(int kind) => kind switch
                               {
                                   1 => counts,
                                   _ => {|FP0304:default|}
                               };

                               public bool Missing() => counts == {|FP0304:default|};
                           }
                           """);
    }

    [TestMethod]
    public Task FP0304_CoreRecordFromReferencedAssembly_Reports()
    {
        const string library = """
                               [Fprog.FunctionalCore]
                               public sealed record Order(string Id, System.Collections.Immutable.ImmutableArray<decimal> Lines);
                               """;
        return FpAnalyzerTestHost.VerifyRuleWithReferenceAssemblyAsync("FP0304", """
                                                                                 [Fprog.FunctionalCore]
                                                                                 public static class Orders
                                                                                 {
                                                                                     public static Order Empty() => new Order("none", {|FP0304:default|});
                                                                                 }
                                                                                 """, library, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0304_EmptyArraysAndTests_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Orders
                           {
                               public static Order Empty() => new Order("none", []);
                               public static Order Named() => new Order("none", ImmutableArray<decimal>.Empty);
                               public static ImmutableArray<int> Created() => ImmutableArray.Create<int>();
                               public static ImmutableArray<int> Filled() => ImmutableArray.Create(1, 2);
                               public static ImmutableArray<int> FromShell(ImmutableArray<int> values) => values.IsDefault ? [] : values;
                               public static bool Nothing(ImmutableArray<int> values) => values.IsDefaultOrEmpty;
                           }
                           """ + Order);
    }

    [TestMethod]
    public Task FP0304_OtherDefaults_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Others
                           {
                               public static int Optional()
                               {
                                   ImmutableArray<int>? values = default;
                                   return values is { } present ? present.Length : 0;
                               }

                               public static bool Absent() => default(ImmutableArray<int>?) is null;
                               public static T Generic<T>() where T : struct => default;
                               public static int Number() => default(int);
                               public static ImmutableArray<int>[] Slots() => new ImmutableArray<int>[3];
                           }
                           """);
    }

    [TestMethod]
    public Task FP0304_OutsideCore_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           public static class Shell
                           {
                               public static ImmutableArray<int> Missing(ImmutableArray<int> values = default) => default;
                               public static ImmutableArray<int> Built() => new();
                           }
                           """);
    }

    private Task VerifyAsync(string source)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0304", source, testContext.CancellationToken);
    }
}
