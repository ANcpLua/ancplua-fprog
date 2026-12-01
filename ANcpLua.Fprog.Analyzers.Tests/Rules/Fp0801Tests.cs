using System.Linq;
using System.Threading.Tasks;
using ancplua_fprog.Rules;
using ancplua_fprog.Tests.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests.Rules;

[TestClass]
public sealed class Fp0801Tests(TestContext testContext)
{
    private const string Config = """
                                  is_global = true
                                  fprog_pure_apis = Trusted
                                  """;

    private const string AcquiredValues = """

                                          namespace Effects
                                          {
                                              public delegate int Read();

                                              public sealed class Cursor : System.IDisposable
                                              {
                                                  public int Slot;
                                                  public int Value { get; }
                                                  public event System.Action Changed = () => 0.ToString();
                                                  public void Dispose() => Changed();
                                                  public int Next() => 1;
                                                  public int this[int index] => index;
                                                  public System.Collections.Generic.List<int>.Enumerator GetEnumerator()
                                                      => new System.Collections.Generic.List<int> { 1 }.GetEnumerator();

                                                  public static int operator +(Cursor value, int offset) => offset;
                                                  public static implicit operator int(Cursor value) => value.Next();
                                                  public static explicit operator string(Cursor value) => "cursor";
                                              }
                                          }

                                          namespace Trusted
                                          {
                                              public static class Source
                                              {
                                                  public static Effects.Cursor Open() => new();
                                                  public static Effects.Read Reader() => () => 1;
                                                  public static Effects.Cursor Current { get; } = new();
                                                  public static int Make(Effects.Cursor cursor) => cursor.Next();
                                                  public static int Count(Effects.Cursor[] cursors) => cursors.Length;
                                                  public static T Infer<T>(T value) => value;
                                                  public static (Effects.Cursor, int) Row => (new(), 1);
                                                  public static View? State => new();
                                              }

                                              public sealed class View { public Effects.Cursor? Current => new(); }
                                          }
                                          """;

    [TestMethod]
    public Task FP0801_WrittenTypeNamesInSignaturesCreationTypeOfAndStaticAccess_Reports()
    {
        return VerifyAsync("""
                           using Reader = System.IO.StreamReader;

                           [Fprog.FunctionalCore]
                           public sealed class Report() : System.IO.{|FP0801:StringReader|}("data")
                           {
                               private readonly {|FP0801:Reader|} _reader = new("file");
                               public {|FP0801:Reader|} Current => _reader;
                               public (int Length, System.IO.{|FP0801:FileInfo|} File) Entry
                                   => (1, new System.IO.{|FP0801:FileInfo|}("file"));
                               public System.Type Type => typeof(System.IO.{|FP0801:StreamReader|});
                               public string Read(object other) => (({|FP0801:Reader|})other).ReadToEnd();
                               public static string Load(string path) => System.IO.{|FP0801:File|}.ReadAllText(path);
                               public static string Tag => System.Environment.{|FP0801:SpecialFolder|}.Desktop.ToString();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_UsesOfTypesInAttributesNameofUsingAndDocs_NoReport()
    {
        return VerifyAsync("""
                           using System.IO;
                           using static System.Console;

                           public sealed class FactAttribute(System.Type type) : System.Attribute
                           {
                               public System.Type Type { get; } = type;
                           }

                           /// <seealso cref="FileInfo"/>
                           [Fact(typeof(FileInfo))]
                           [Fprog.FunctionalCore]
                           public static class Docs
                           {
                               public static string Name => nameof(System.IO.FileInfo);
                               public static string OtherName => nameof(System.Console.WriteLine);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_UnqualifiedAndExtensionMemberNames_Reports()
    {
        return VerifyAsync("""
                           using static System.IO.File;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static string Read(string path) => {|FP0801:ReadAllText|}(path);
                               public static System.Func<string, string> ReadLater() => {|FP0801:ReadAllText|};
                               public static int Par(int[] values) => values.{|FP0801:AsParallel|}().Count();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_MembersOfExternalTypeAndReceiverChainOnce_Reports()
    {
        return VerifyAsync("""
                           public static class External
                           {
                               public static System.IO.StreamReader Open(string path) => new(path);
                           }

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static string Read(string path) =>
                                   {|FP0801:External|}.Open(path).ReadToEnd();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_InferredMemberIndexerAndDelegateUses_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Compute()
                                      {
                                          var cursor = Source.Open();
                                          var callback = Source.Reader();
                                          var next = cursor.{|FP0801:Next|};
                                          cursor.{|FP0801:Changed|} += () => 0.ToString();
                                          return cursor.{|FP0801:Value|} + cursor.{|FP0801:Slot|}
                                              + {|FP0801:cursor[0]|} + {|FP0801:callback|}() + next();
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_ConditionalAndInferredMemberWithoutWrittenName_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Unwrap()
                                      {
                                          var (inferred, _) = Source.Row;
                                          return inferred?.{|FP0801:Next|}() ?? 0;
                                      }

                                      public static int Invoke()
                                      {
                                          var current = Source.Infer({|FP0801:Source.Current|});
                                          return current.{|FP0801:Next|}();
                                      }

                                      public static int Conditional() => Source.State?.Current?.{|FP0801:Next|}() ?? 0;
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_WrittenDeclarationAnchorsNamedMembersIndexerAndDelegateOnce_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.IO;

                           public delegate int Read();
                           public sealed class Table { public int this[int index] => index; }

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static int Count({|FP0801:Read|} read, {|FP0801:Table|} table, {|FP0801:StreamReader|} input)
                                   => read() + table[0] + input.ReadToEnd().Length;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_OperatorsAndConversionsWithoutTypeName_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Arithmetic() => Source.Open() {|FP0801:+|} 1;
                                      public static int Implicit() => {|FP0801:Source.Open()|};
                                      public static string Explicit() => {|FP0801:(|}string)Source.Open();
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_WrittenDeclarationAnchorsOperatorsAndConversionsOnce_Reports()
    {
        return VerifyTrustedAsync("""
                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Arithmetic(Effects.{|FP0801:Cursor|} source) => (int)source + (source + 1);
                                      public static int Implicit(Effects.{|FP0801:Cursor|} source) => source;
                                      public static string Explicit(Effects.{|FP0801:Cursor|} source) => (string)source;
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_UnanchoredValueInForeachUsingArgumentAndReturn_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static object Read() => {|FP0801:Source.Current|};
                                      private static object Wrap(object value) => value;
                                      public static object Pass() => Wrap({|FP0801:Source.Open()|});

                                      public static int Sum()
                                      {
                                          var source = Source.Open();
                                          int sum = 0;
                                          foreach (var item in {|FP0801:source|})
                                              sum += item;

                                          using ({|FP0801:source|}) { }
                                          using var other = {|FP0801:Source.Open()|};
                                          return sum;
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_WrittenDeclarationAnchorsForeachUsingArgumentAndReturnOnce_Reports()
    {
        return VerifyTrustedAsync("""
                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static object Read(Effects.{|FP0801:Cursor|} source)
                                      {
                                          foreach (var value in source) { }
                                          using (source) { }
                                          return Wrap(source);
                                      }

                                      private static object Wrap(object value) => value;
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_TargetTypedNewOfUnwrittenType_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Compute() => Source.Make({|FP0801:new|}());
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_TargetTypedNewInCollectionExpressionAnchoredByWrittenType_Reports()
    {
        return VerifyTrustedAsync("""
                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static Effects.{|FP0801:Cursor|}[] Pair() => [new(), new()];

                                      public static int Sample()
                                      {
                                          Effects.{|FP0801:Cursor|}[][] named = [[new()], [new(), new()]];
                                          return named.Length;
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_TargetTypedNewInCollectionExpressionOfUnwrittenType_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Compute() => Source.Count([{|FP0801:new|}(), {|FP0801:new|}()]);
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_ArrayOfShellTypeNamesItsElementType_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0801", """
                                                            [Fprog.FunctionalCore]
                                                            public static class Report
                                                            {
                                                                private static T Same<T>(T value) => value;

                                                                public static int First(Effects.{|FP0801:Cursor|}[] values)
                                                                    => {|#0:Same(values)[0]|}.Next();
                                                            }
                                                            """ + AcquiredValues, Config, testContext.CancellationToken,
            new DiagnosticResult("FP0801", DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Cursor"));
    }

    [TestMethod]
    public Task FP0801_TargetTypedNewAnchoredByTypeWrittenInCoreOnce_Reports()
    {
        return VerifyTrustedAsync("""
                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static Effects.{|FP0801:Cursor|} P { get; } = new();
                                      public static Effects.{|FP0801:Cursor|} Make() => new();
                                      private static int Use(Effects.{|FP0801:Cursor|} value) => value.Next();

                                      public static int Sample()
                                      {
                                          Effects.{|FP0801:Cursor|} named = new();
                                          return Use(named) + Use(new());
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_LockAndStyleOfExplicitThreadingType_Reports()
    {
        return VerifyAsync("""
                           using System.Threading;

                           [Fprog.FunctionalCore]
                           public static class Work
                           {
                               public static int Run({|FP0801:Lock|} gate)
                               {
                                   {|FP0801:lock|} (gate) { return 1; }
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_PerFileTrustedApiConfigLeavesOutSiblingNamespace_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0801", """
            namespace Helpers.Pure
            {
                public static class Maths { public static int Twice(int n) => n * 2; }
            }

            namespace Helpers.Edge
            {
                public static class Maths { public static int Twice(int n) => n * 2; }
            }

            namespace Domain
            {
                [Fprog.FunctionalCore]
                public static class Work
                {
                    public static int Value() => Helpers.Pure.Maths.Twice(2) + Helpers.Edge.{|FP0801:Maths|}.Twice(1);
                }
            }
            """, "root = true\n[*.cs]\nfprog_pure_apis = Helpers.Pure", testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0801_CoreNestedInShellType_Reports()
    {
        return VerifyAsync("""
                           public sealed class Outer
                           {
                               public static bool Exists() => System.IO.File.Exists("path");

                               [Fprog.FunctionalCore]
                               public static class Inner
                               {
                                   public static bool Exists() => System.IO.{|FP0801:File|}.Exists("path");
                               }
                           }
                           """);
    }

    [TestMethod]
    public async Task FP0801_AssemblyCoreTopLevelStatement_Reports()
    {
        var compilation = TestCompilation.CreateProgram("""
            [assembly: Fprog.FunctionalCore]
            return System.IO.File.Exists("path") ? 0 : 1;
            """);
        var analyzer = new Fp0801ShellBoundaryAnalyzer();
        var cancellationToken = testContext.CancellationToken;
        var result = await compilation.WithAnalyzer(analyzer).GetAnalysisResultAsync(cancellationToken);
        var diagnostic = result.GetAllDiagnostics(analyzer).Single();

        Assert.AreEqual("FP0801", diagnostic.Id);
        Assert.AreEqual("File", compilation.SyntaxTrees.First().GetText(cancellationToken).ToString(diagnostic.Location.SourceSpan));
    }

    [TestMethod]
    public Task FP0801_ExtensionOfShellClassBoundWithoutItsName_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;

                           [Fprog.FunctionalCore]
                           public sealed record ReportInput(string Path);

                           public static class ReportReading
                           {
                               public static IEnumerator<string> GetEnumerator(this ReportInput input)
                                   => System.IO.File.ReadLines(input.Path).GetEnumerator();

                               public static void Deconstruct(this ReportInput input, out string text, out int length)
                               {
                                   text = System.IO.File.ReadAllText(input.Path);
                                   length = text.Length;
                               }

                               public static System.Runtime.CompilerServices.TaskAwaiter<string> GetAwaiter(this ReportInput input)
                                   => System.IO.File.ReadAllTextAsync(input.Path).GetAwaiter();
                           }

                           [Fprog.FunctionalCore]
                           public static class Reports
                           {
                               public static int Count(ReportInput input)
                               {
                                   var count = 0;
                                   foreach (var line in {|FP0801:input|})
                                       count += line.Length;

                                   return count;
                               }

                               public static int Split(ReportInput input)
                               {
                                   var (text, length) = {|FP0801:input|};
                                   return text.Length + length;
                               }

                               public static int Assign(ReportInput input)
                               {
                                   string text;
                                   int length;
                                   (text, length) = {|FP0801:input|};
                                   return text.Length + length;
                               }

                               public static int Match(ReportInput input) => input is {|FP0801:(var text, var length)|} ? length : 0;

                               public static async System.Threading.Tasks.Task<int> Wait(ReportInput input)
                                   => (await {|FP0801:input|}).Length;

                               public static int Named(ReportInput input)
                               {
                                   using var lines = input.{|FP0801:GetEnumerator|}();
                                   return lines.MoveNext() ? 1 : 0;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_QueryClauseBoundToExtensionOfShellClass_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public sealed record ReportInput(string Path);

                           public static class ReportReading
                           {
                               public static IEnumerable<T> Select<T>(this ReportInput input, Func<string, T> map)
                                   => System.IO.File.ReadLines(input.Path).Select(map);

                               public static IEnumerable<string> Where(this ReportInput input, Func<string, bool> keep)
                                   => System.IO.File.ReadLines(input.Path).Where(keep);

                               public static IOrderedEnumerable<string> OrderBy<TKey>(this ReportInput input, Func<string, TKey> key)
                                   => System.IO.File.ReadLines(input.Path).OrderBy(key);
                           }

                           [Fprog.FunctionalCore]
                           public static class Reports
                           {
                               public static IEnumerable<int> Lengths(ReportInput input)
                                   => from line in input {|FP0801:select|} line.Length;

                               public static IEnumerable<string> Filled(ReportInput input)
                                   => from line in input {|FP0801:where|} line.Length > 0 select line;

                               public static IEnumerable<string> Sorted(ReportInput input)
                                   => from line in input {|FP0801:orderby|} line.Length select line;

                               public static IEnumerable<int> Continued(ReportInput input)
                                   => from line in input {|FP0801:select|} line.Length into length where length > 1 select length;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_QueryOverPureOrCoreExtension_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public sealed record Lines(ImmutableArray<string> Items);

                           [Fprog.FunctionalCore]
                           public static class LineQueries
                           {
                               public static IEnumerable<T> Select<T>(this Lines lines, Func<string, T> map)
                                   => lines.Items.Select(map);
                           }

                           [Fprog.FunctionalCore]
                           public static class Reports
                           {
                               public static IEnumerable<int> OverCore(Lines lines) => from line in lines select line.Length;

                               public static IEnumerable<int> OverEnumerable(IEnumerable<string> lines)
                                   => from line in lines
                                       where line.Length > 1
                                       orderby line.Length
                                       select line.Length;
                           }
                           """);
    }

    // The directory is a Shell value and enters at its written type. The query over it adds nothing.
    [TestMethod]
    public Task FP0801_QueryOverShellValue_ReportsTheValueOnce()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.IO;
                           using System.Linq;

                           public static class DirectoryReading
                           {
                               public static IEnumerable<T> Select<T>(this DirectoryInfo directory, Func<string, T> map)
                                   => directory.EnumerateFiles().Select(file => map(file.Name));
                           }

                           [Fprog.FunctionalCore]
                           public static class Reports
                           {
                               public static IEnumerable<int> Sizes({|FP0801:DirectoryInfo|} directory)
                                   => from name in directory select name.Length;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_ExtensionOfCoreClassBoundWithoutItsName_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public sealed record Lines(ImmutableArray<string> Items);

                           [Fprog.FunctionalCore]
                           public static class LineReading
                           {
                               public static ImmutableArray<string>.Enumerator GetEnumerator(this Lines lines)
                                   => lines.Items.GetEnumerator();
                           }

                           [Fprog.FunctionalCore]
                           public static class Reports
                           {
                               public static int Count(Lines lines)
                               {
                                   var count = 0;
                                   foreach (var line in lines)
                                       count += line.Length;

                                   return count;
                               }

                               public static int Pairs(KeyValuePair<string, int> pair, ImmutableDictionary<string, int> all)
                               {
                                   var (key, value) = pair;
                                   foreach (var (name, size) in all)
                                       value += name.Length + size;

                                   return key.Length + value;
                               }
                           }
                           """);
    }

    [TestMethod]
    public async Task FP0801_FilterSpanTouchingTheName_Reports()
    {
        var compilation = TestCompilation.Create("""
            [Fprog.FunctionalCore]
            public static class Work
            {
                public static bool Exists() => System.IO.File.Exists("path");
            }
            """);
        var method = compilation.GetMethodDeclaration("Exists");
        var name = method.DescendantNodes().OfType<IdentifierNameSyntax>().Single(n => n.Identifier.ValueText == "File").Span;
        var model = compilation.GetSemanticModel(method.SyntaxTree);
        var analyzer = new Fp0801ShellBoundaryAnalyzer();
        var cancellationToken = testContext.CancellationToken;
        var whole = await compilation.WithAnalyzer(analyzer).GetAnalysisResultAsync(model, null, cancellationToken);

        // A caret inside the name, a caret at its end, and the dot that follows it.
        foreach (var span in new[] { new TextSpan(name.Start + 1, 0), new TextSpan(name.End, 0), new TextSpan(name.End, 1) })
        {
            var part = await compilation.WithAnalyzer(analyzer).GetAnalysisResultAsync(model, span, cancellationToken);
            var expected = whole.GetAllDiagnostics(analyzer).Where(d => span.IntersectsWith(d.Location.SourceSpan)).ToArray();

            Assert.HasCount(1, expected);
            Assert.AreSequenceEqual(expected, part.GetAllDiagnostics(analyzer));
        }
    }

    [TestMethod]
    public async Task FP0801_FilterSpanUsesLocalAnchorOutsideTheSpan_Reports()
    {
        var compilation = TestCompilation.Create("""
            [Fprog.FunctionalCore]
            public static class Work
            {
                public static (string?, bool) Read()
                {
                    var reader = new System.IO.StreamReader("path");
                    return (reader.ReadLine(), System.IO.File.Exists("path"));
                }
            }
            """);
        var method = compilation.GetMethodDeclaration("Read");
        var span = method.DescendantNodes().OfType<ReturnStatementSyntax>().Single().Span;
        var model = compilation.GetSemanticModel(method.SyntaxTree);
        var analyzer = new Fp0801ShellBoundaryAnalyzer();
        var cancellationToken = testContext.CancellationToken;

        var whole = await compilation.WithAnalyzer(analyzer).GetAnalysisResultAsync(model, null, cancellationToken);
        var part = await compilation.WithAnalyzer(analyzer).GetAnalysisResultAsync(model, span, cancellationToken);
        var expected = whole.GetAllDiagnostics(analyzer).Where(d => span.IntersectsWith(d.Location.SourceSpan)).ToArray();

        Assert.HasCount(1, expected);
        Assert.AreEqual("File", method.SyntaxTree.GetText(cancellationToken).ToString(expected[0].Location.SourceSpan));
        Assert.AreSequenceEqual(expected, part.GetAllDiagnostics(analyzer));
    }

    [TestMethod]
    public Task FP0801_CorePureAndAsyncTypes_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Immutable;
                           using System.Globalization;
                           using System.Text.Unicode;
                           using System.Threading.Tasks;

                           [Fprog.FunctionalCore]
                           public sealed record Data(int Value);

                           [Fprog.FunctionalCore]
                           public static class Work
                           {
                               public static ImmutableArray<Data> Produce() => [new Data(1)];
                               public static string Format(int n) => n.ToString(CultureInfo.InvariantCulture);
                               public static Task<Data> Wrap(Data data) => Task.FromResult(data);
                               public static UnicodeRange Range() => UnicodeRange.Create('a', 'z');
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_ReferencedCoreTypeAndInterface_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleWithReferencedAssemblyAsync("FP0801", """
            using Domain;

            [Fprog.FunctionalCore]
            public static class Work
            {
                public static Count Run(ICounter input) => new Count(input.Get());
            }
            """, ReferencedAssemblySources.CoreTypes, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0801_ReferencedUnmarkedSiblingType_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleWithReferencedAssemblyAsync("FP0801", """
            [Fprog.FunctionalCore]
            public static class Work
            {
                public static int Read(Domain.{|FP0801:ExternalCount|} external) => external.Value;
            }
            """, ReferencedAssemblySources.CoreTypes, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0801_UnionHeaderAndMemberAreAnalyzedOnce_Reports()
    {
        return VerifyAsync("""
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public union Upload({|FP0801:FileInfo|}, string)
                           {
                               public static {|FP0801:FileInfo|} Read(string path) => new(path);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_OutsideCoreAndGeneratedMembers_NoReport()
    {
        return VerifyAsync("""
                           public static class Outside
                           {
                               public static string Read() => System.IO.File.ReadAllText("file");
                           }

                           [Fprog.FunctionalCore]
                           public static class Work
                           {
                               [System.CodeDom.Compiler.GeneratedCode("test", "1")]
                               public static string Generated() => System.IO.File.ReadAllText("file");

                               public static string Value() => "ready";
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_RandomEnvironmentAndTimeProvider_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using static System.Environment;

                           [Fprog.FunctionalCore]
                           public static class Work
                           {
                               public static int Capacity() => {|FP0801:ProcessorCount|};
                               public static int Roll({|FP0801:Random|} random) => random.Next(1, 7);
                               public static int Seeded() => new {|FP0801:Random|}(42).Next();
                               public static bool IsLate(DateTimeOffset due, {|FP0801:TimeProvider|} clock) => clock.GetUtcNow() > due;
                               public static DateTimeOffset MachineTime() => {|FP0801:TimeProvider|}.System.GetUtcNow();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_LocalInitializedWithWrittenConstruction_NoReport()
    {
        return VerifyAsync("""
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static string Read(string path)
                               {
                                   var reader = new {|FP0801:StreamReader|}(path);
                                   return reader.ReadLine() + reader.ReadLine();
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_LocalCopiedFromWrittenParameter_NoReport()
    {
        return VerifyAsync("""
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static string Read({|FP0801:StreamReader|} reader)
                               {
                                   var copy = reader;
                                   return copy.ReadLine() + copy.ReadLine();
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_LongChainOfAnchoredLocals_NoReport()
    {
        var assignments = string.Join("\n", Enumerable.Range(1, 256)
            .Select(index => $"var reader{index} = reader{index - 1};"));
        return VerifyAsync($$"""
                             using System.IO;

                             [Fprog.FunctionalCore]
                             public static class Report
                             {
                                 public static string Read({|FP0801:StreamReader|} reader0)
                                 {
                                     {{assignments}}
                                     return reader256.ReadToEnd();
                                 }
                             }
                             """);
    }

    [TestMethod]
    public Task FP0801_AllAssignmentsAnchorLocalIncludingAliasCycle_NoReport()
    {
        return VerifyAsync("""
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static string Read({|FP0801:StreamReader|} first,
                                   {|FP0801:StreamReader|} second, bool replace)
                               {
                                   var reader = first;
                                   var copy = reader;
                                   if (replace)
                                       reader = second;
                                   else
                                       reader = copy;
                                   return reader.ReadLine() + copy.ReadLine();
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_ForeachVariableInheritsCollectionAnchor_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static int Read(IEnumerable<{|FP0801:StreamReader|}> readers)
                               {
                                   var length = 0;
                                   foreach (var reader in readers)
                                       length += reader.ReadToEnd().Length;
                                   return length;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_ForeachOverInferredArrayWithWrittenElementType_NoReport()
    {
        return VerifyAsync("""
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static int Read()
                               {
                                   var readers = new {|FP0801:StreamReader|}[0];
                                   var length = 0;
                                   foreach (var reader in readers)
                                       length += reader.ReadToEnd().Length;
                                   return length;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_PatternVariableInheritsInputAnchor_NoReport()
    {
        return VerifyAsync("""
                           using System.IO;

                           [Fprog.FunctionalCore]
                           public static class Report
                           {
                               public static string Read({|FP0801:StreamReader|}? reader)
                                   => reader is { } copy ? copy.ReadToEnd() : "";
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_DeconstructionUsesTheSelectedComponentAnchor_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Read(Effects.{|FP0801:Cursor|} cursor)
                                      {
                                          var (first, second) = (cursor, Source.Open());
                                          return first.Next() + second.{|FP0801:Next|}();
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_UsingDeclarationAnchorsTheInferredLocal_NoReport()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Read()
                                      {
                                          using var cursor = {|FP0801:Source.Open()|};
                                          var copy = cursor;
                                          return copy.Next();
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_LocalFromPureSource_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Read()
                                      {
                                          var cursor = Source.Open();
                                          return cursor.{|FP0801:Next|}();
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    public Task FP0801_OneUnanchoredReassignmentOfLocal_Reports()
    {
        return VerifyTrustedAsync("""
                                  using Trusted;

                                  [Fprog.FunctionalCore]
                                  public static class Report
                                  {
                                      public static int Read(Effects.{|FP0801:Cursor|} input, bool replace)
                                      {
                                          var cursor = input;
                                          if (replace)
                                              cursor = Source.Open();
                                          return cursor.{|FP0801:Next|}();
                                      }
                                  }
                                  """);
    }

    [TestMethod]
    [DataRow("flag ? input : Source.Open()")]
    [DataRow("input ?? Source.Open()")]
    [DataRow("flag switch { true => input, false => Source.Open() }")]
    public Task FP0801_OneUnanchoredAlternativeOfAnAssignment_Reports(string initializer)
    {
        return VerifyTrustedAsync($$"""
                                    using Trusted;

                                    [Fprog.FunctionalCore]
                                    public static class Report
                                    {
                                        public static int Read(Effects.{|FP0801:Cursor|}? input, bool flag)
                                        {
                                            var cursor = {{initializer}};
                                            return cursor.{|FP0801:Next|}();
                                        }
                                    }
                                    """);
    }

    [TestMethod]
    public Task FP0801_ShellCodeThatRunsBetweenATestAndAUse_Reports()
    {
        // FP0302 leaves the code a member calls to the rules of that code. Shell code enters core code where its
        // type is written or its value first appears, before it can run between a test and a use.
        return VerifyAsync("""
                           using System;
                           using System.Collections;
                           using System.Collections.Generic;
                           using System.Runtime.CompilerServices;
                           using System.Runtime.InteropServices;

                           public static class Counter
                           {
                               public static int Divisor = 1;
                           }

                           [CollectionBuilder(typeof(Bag), nameof(Bag.Create))]
                           public sealed class Bag : IEnumerable<int>
                           {
                               public static Bag Create(ReadOnlySpan<int> items)
                               {
                                   Counter.Divisor = 0;
                                   return new Bag();
                               }

                               public IEnumerator<int> GetEnumerator() => ((IEnumerable<int>)Array.Empty<int>()).GetEnumerator();
                               IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
                           }

                           public sealed class Probe
                           {
                               public int Count
                               {
                                   get
                                   {
                                       Counter.Divisor = 0;
                                       return 1;
                                   }
                               }

                               public int this[int index] => 0;
                           }

                           public static class Trigger
                           {
                               public static readonly int Value;

                               static Trigger()
                               {
                                   Counter.Divisor = 0;
                                   Value = 1;
                               }
                           }

                           public static class Store
                           {
                               public static readonly List<int> Items = [1];
                               public static void Reset() => Items.Clear();
                           }

                           public static class Runner
                           {
                               public static void Run(Action action) => action();
                           }

                           public sealed class Owner
                           {
                               private readonly List<int> _items = [1];

                               public void Reset() => _items.Clear();

                               public List<int> Items => _items;
                           }

                           [Fprog.FunctionalCore]
                           public static class Guards
                           {
                               public static int CollectionBuilder(int total)
                               {
                                   if ({|FP0801:Counter|}.Divisor == 0)
                                       return 0;

                                   {|FP0801:Bag|} bag = [1];
                                   return total / {|FP0801:Counter|}.Divisor;
                               }

                               public static int ListPattern({|FP0801:Probe|} probe, int total, int[] values)
                               {
                                   if (values.Length == 0)
                                       return 0;

                                   var single = probe is [_];
                                   return values[0] + total;
                               }

                               public static int StaticConstructor(List<int> items)
                               {
                                   if (items.Count == 0)
                                       return 0;

                                   var touched = {|FP0801:Trigger|}.Value;
                                   return items[0] + touched;
                               }

                               public static int StaticStore()
                               {
                                   var items = {|FP0801:Store|}.Items;
                                   if (items.Count == 0)
                                       return 0;

                                   {|FP0801:Store|}.Reset();
                                   return items[0];
                               }

                               public static int OwnerCall({|FP0801:Owner|} owner)
                               {
                                   var items = owner.Items;
                                   if (items.Count == 0)
                                       return 0;

                                   owner.Reset();
                                   return items[0];
                               }

                               public static int MethodGroup(List<int> items)
                               {
                                   if (items.Count == 0)
                                       return 0;

                                   {|FP0801:Runner|}.Run(items.Clear);
                                   return items[0];
                               }

                               public static int SetCount(List<int> items)
                               {
                                   if (items.Count == 0)
                                       return 0;

                                   {|FP0801:CollectionsMarshal|}.SetCount(items, 0);
                                   return items[0];
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_SerializerAndRegexAreShell_Reports()
    {
        // B14, B15 and C6 of the 2026-11-28 review: System.Text.Json and System.Text.RegularExpressions lie below
        // System.Text and are Shell all the same.
        return VerifyAsync("""
                           using System.Text.Json;
                           using System.Text.RegularExpressions;

                           [Fprog.FunctionalCore]
                           public sealed record Order(string Id);

                           [Fprog.FunctionalCore]
                           public static class Boundary
                           {
                               public static Order? Read(string json) => {|FP0801:JsonSerializer|}.Deserialize<Order>(json);

                               public static bool Matches(string pattern, string input) => {|FP0801:Regex|}.IsMatch(input, pattern);

                               public static bool HasLetter(string input, string letter)
                                   => {|FP0801:Regex|}.IsMatch(input, letter, {|FP0801:RegexOptions|}.IgnoreCase);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0801_SerializerNamedInPureApis_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0801", """
            using System.Text.Json;

            [Fprog.FunctionalCore]
            public static class Boundary
            {
                public static string Write(int[] values) => JsonSerializer.Serialize(values);
            }
            """, "is_global = true\nfprog_pure_apis = System.Text.Json", testContext.CancellationToken);
    }

    private Task VerifyAsync(string source)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0801", source, testContext.CancellationToken);
    }

    private Task VerifyTrustedAsync(string source)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0801", source + AcquiredValues, Config, testContext.CancellationToken);
    }
}
