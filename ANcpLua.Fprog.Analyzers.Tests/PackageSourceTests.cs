using System.Linq;
using System.Threading.Tasks;
using ancplua_fprog.Shared;
using ancplua_fprog.Tests.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests;

/// <summary>
///     <c>contentFiles/FprogTypes.cs</c>: the package's <c>Fprog.Option&lt;T&gt;</c> and <c>Fprog.Result&lt;T, TError&gt;</c>
///     (AGENTS.md, "Package and release").
/// </summary>
[TestClass]
public sealed class PackageSourceTests(TestContext testContext)
{
    private static readonly string[] TypeNames =
        ["Fprog.Some`1", "Fprog.None", "Fprog.Option`1", "Fprog.Ok`1", "Fprog.Error`1", "Fprog.Result`2"];

    [TestMethod]
    public void FprogTypes_WithoutDefine_DeclaresNothing()
    {
        var compilation = TestCompilation.Create(PackageSources.FprogTypes);

        foreach (var name in TypeNames)
            Assert.IsNull(compilation.GetTypeByMetadataName(name), name);
    }

    [TestMethod]
    public void FprogTypes_WithDefine_DeclaresPublicCoreUnions()
    {
        var compilation = TestCompilation.Create(PackageSources.FprogTypesWithDefine);

        foreach (var name in TypeNames)
        {
            var type = compilation.GetNamedType(name);
            Assert.AreEqual(Accessibility.Public, type.DeclaredAccessibility, name);
            Assert.IsTrue(CoreScope.IsInCore(type), name);
        }

        Assert.AreEqual("Fprog.Some<T>, Fprog.None", CaseNames(compilation.GetNamedType("Fprog.Option`1")));
        Assert.AreEqual("Fprog.Ok<T>, Fprog.Error<TError>", CaseNames(compilation.GetNamedType("Fprog.Result`2")));
    }

    [TestMethod]
    public Task FprogTypes_DeclarationsAndUsesInOneProject_NoReport()
    {
        return FpAnalyzerTestHost.VerifyAllAsync(PackageSources.FprogTypesAnalyzed + """

            namespace Uses
            {
                using System.Collections.Immutable;
                using System.Globalization;
                using Fprog;

                [Fprog.FunctionalCore]
                public static class Orders
                {
                    public static Option<decimal> First(ImmutableArray<decimal> lines)
                        => lines is [var first, ..] ? new Some<decimal>(first) : new None();

                    public static Result<int, string> Divide(int a, int d)
                        => d != 0 ? new Ok<int>(a / d) : new Error<string>("divisor is zero");

                    public static string Show(Option<decimal> option) => option switch
                    {
                        Some<decimal> some => some.Value.ToString(CultureInfo.InvariantCulture),
                        None => "none",
                    };

                    public static Result<int, string> Twice(Result<int, string> result) => result switch
                    {
                        Ok<int> ok => new Ok<int>(ok.Value * 2),
                        Error<string> error => error,
                    };
                }
            }
            """, testContext.CancellationToken);
    }

    /// <summary>
    ///     The two-project consumer of the Playground in one test: a domain library that defines <c>FPROG_TYPES</c>
    ///     returns <c>Option&lt;T&gt;</c> from a core method, and a consumer without the define matches on it.
    /// </summary>
    [TestMethod]
    public Task FprogTypes_FromReferencedDomainProject_NoReport()
    {
        return FpAnalyzerTestHost.VerifyAllWithReferenceAssemblyAsync("""
            using System.Collections.Immutable;
            using Domain;
            using Fprog;

            public static class Greeter
            {
                public static string Greet(ImmutableArray<string> names, string wanted) => Names.Find(names, wanted) switch
                {
                    Some<string> found => "Hello, " + found.Value,
                    None => "Nobody by that name",
                };
            }

            [Fprog.FunctionalCore]
            public static class Lengths
            {
                public static Result<int, string> Of(Option<string> name) => name switch
                {
                    Some<string> found => new Ok<int>(found.Value.Length),
                    None => new Error<string>("no name"),
                };
            }
            """, PackageSources.FprogTypesWithDefine + """

            namespace Domain
            {
                using System.Collections.Immutable;
                using Fprog;

                [Fprog.FunctionalCore]
                public static class Names
                {
                    public static Option<string> Find(ImmutableArray<string> names, string wanted)
                        => names.Contains(wanted) ? new Some<string>(wanted) : new None();
                }
            }
            """, testContext.CancellationToken);
    }

    private static string CaseNames(ITypeSymbol union)
    {
        Assert.IsTrue(union.IsUnion);
        return string.Join(", ", union.UnionCaseTypes.Select(static type => type.ToDisplayString()));
    }
}
