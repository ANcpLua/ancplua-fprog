using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ancplua_fprog.Tests.Rules;

[TestClass]
public sealed class Fp0102Tests(TestContext testContext)
{
    [TestMethod]
    [DataRow("DateTime.{|FP0102:Now|}")]
    [DataRow("System.DateTime.{|FP0102:UtcNow|}")]
    [DataRow("global::System.DateTime.{|FP0102:Today|}")]
    [DataRow("DateTimeOffset.{|FP0102:Now|}")]
    [DataRow("DateTimeOffset.{|FP0102:UtcNow|}")]
    [DataRow("TimeZoneInfo.{|FP0102:Local|}")]
    [DataRow("TimeZoneInfo.{|FP0102:FindSystemTimeZoneById|}(zone)")]
    [DataRow("TimeZoneInfo.{|FP0102:TryFindSystemTimeZoneById|}(zone, out _)")]
    [DataRow("TimeZoneInfo.{|FP0102:GetSystemTimeZones|}()")]
    [DataRow("date.{|FP0102:ToLocalTime|}()")]
    [DataRow("date.{|FP0102:ToUniversalTime|}()")]
    [DataRow("offset.{|FP0102:ToLocalTime|}()")]
    [DataRow("offset.{|FP0102:LocalDateTime|}")]
    [DataRow("Guid.{|FP0102:NewGuid|}()")]
    [DataRow("Guid.{|FP0102:CreateVersion7|}()")]
    [DataRow("Guid.{|FP0102:CreateVersion7|}(offset)")]
    [DataRow("CultureInfo.{|FP0102:CurrentCulture|}")]
    [DataRow("CultureInfo.{|FP0102:CurrentUICulture|}")]
    [DataRow("CultureInfo.{|FP0102:DefaultThreadCurrentCulture|}")]
    [DataRow("CultureInfo.{|FP0102:DefaultThreadCurrentUICulture|}")]
    [DataRow("CultureInfo.{|FP0102:InstalledUICulture|}")]
    [DataRow("RegionInfo.{|FP0102:CurrentRegion|}")]
    [DataRow("NumberFormatInfo.{|FP0102:CurrentInfo|}")]
    [DataRow("DateTimeFormatInfo.{|FP0102:CurrentInfo|}")]
    [DataRow("StringComparer.{|FP0102:CurrentCulture|}")]
    [DataRow("StringComparer.{|FP0102:CurrentCultureIgnoreCase|}")]
    [DataRow("StringComparison.{|FP0102:CurrentCulture|}")]
    [DataRow("StringComparison.{|FP0102:CurrentCultureIgnoreCase|}")]
    [DataRow("char.{|FP0102:ToUpper|}(letter)")]
    [DataRow("char.{|FP0102:ToLower|}(letter)")]
    public Task FP0102_HiddenPlatformMember_Reports(string expression)
    {
        return VerifyAsync($$"""
                             using System;
                             using System.Globalization;

                             [Fprog.FunctionalCore]
                             public static class Sample
                             {
                                 public static object Test(DateTime date, DateTimeOffset offset, string zone, char letter) => {{expression}};
                             }
                             """);
    }

    [TestMethod]
    public Task FP0102_HiddenMembersThroughAliasesStaticImportsAndMethodGroups_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using Clock = System.DateTimeOffset;
                           using static System.DateTime;

                           [Fprog.FunctionalCore]
                           public static class Sample
                           {
                               public static DateTime Reading() => {|FP0102:Now|};
                               public static DateTimeOffset Other() => Clock.{|FP0102:UtcNow|};
                               public static Func<Guid> Next() => Guid.{|FP0102:NewGuid|};
                               public static Func<Guid> Version7() => Guid.{|FP0102:CreateVersion7|};
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashCodeMethodsInCore_Reports()
    {
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public sealed class Book(int pages)
                           {
                               public int GetHashCode(int seed) => pages + seed;
                           }

                           [Fprog.FunctionalCore]
                           public static class Shards
                           {
                               public static int Run(Book book, object key)
                               {
                                   var hash = new HashCode();
                                   hash.{|FP0102:Add|}(key);
                                   return hash.{|FP0102:ToHashCode|}() + book.{|FP0102:GetHashCode|}(1)
                                       + key.{|FP0102:GetHashCode|}() + HashCode.{|FP0102:Combine|}(key, 10);
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashingInsideGetHashCodeOverride_NoReport()
    {
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public sealed class Book(string title)
                           {
                               public override int GetHashCode()
                               {
                                   var hash = new HashCode();
                                   hash.Add(title.GetHashCode());
                                   return HashCode.Combine(hash.ToHashCode(), title.Length);
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_PureMutableStaticFieldsAndProperties_Reports()
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0102", """
            using Trusted;

            namespace Trusted
            {
                public static class Global
                {
                    public static int Count;
                    public static int Last { get; set; }
                }
            }

            [Fprog.FunctionalCore]
            public static class Sample
            {
                public static int Read() => Global.{|FP0102:Count|} + Global.{|FP0102:Last|};
                public static int Update(int n)
                {
                    Global.{|FP0102:Count|} += n;
                    return Global.{|FP0102:Last|} = n;
                }
            }
            """, "is_global = true\nfprog_pure_apis = Trusted", testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0102_ConstantsReadonlyStateAndInstanceMembers_NoReport()
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0102", """
            using Trusted;

            namespace Trusted
            {
                public sealed class Value
                {
                    public const int Constant = 1;
                    public static readonly int ReadOnly = 2;
                    public static int Getter { get; } = 3;
                    public int Instance { get; set; }
                }
            }

            [Fprog.FunctionalCore]
            public static class Sample
            {
                public static int Evaluate(Value value) => Value.Constant + Value.ReadOnly + Value.Getter + value.Instance;
            }
            """, "is_global = true\nfprog_pure_apis = Trusted", testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0102_ShellMembersBelongToFP0801_NoReport()
    {
        return VerifyAsync("""
                           using System;

                           public static class Edge
                           {
                               public static int State { get; set; }
                           }

                           [Fprog.FunctionalCore]
                           public static class Sample
                           {
                               public static int Next(Random random) => random.Next() + Environment.ProcessorCount + Edge.State;
                               public static DateTimeOffset Utc(TimeProvider provider) => provider.GetUtcNow();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_DeterministicLookalikeNameofAndOutsideCore_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Globalization;

                           public static class Outside
                           {
                               public static DateTime Read() => System.DateTime.Now;
                           }

                           [Fprog.FunctionalCore]
                           public static class Sample
                           {
                               public static string Name => nameof(System.DateTime.Now);
                               public static DateTimeOffset Deterministic(DateTimeOffset date, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(date, zone);
                               public static TimeZoneInfo Utc => TimeZoneInfo.Utc;
                               public static CultureInfo Culture => CultureInfo.InvariantCulture;
                               public static StringComparer Comparer => StringComparer.Ordinal;
                               public static Guid Id => Guid.Empty;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HiddenInputsInNestedAndLocalFunctions_Reports()
    {
        return VerifyAsync("""
                           using System;
                           [assembly: Fprog.FunctionalCore]

                           public static class Outer
                           {
                               public static class Inner
                               {
                                   public static Func<DateTime> Clock()
                                   {
                                       DateTime Read() => DateTime.{|FP0102:Now|};
                                       return () => DateTime.{|FP0102:Today|} > Read() ? DateTime.MinValue : Read();
                                   }
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_GeneratedCode_NoReport()
    {
        return VerifyAsync("""
                           // <auto-generated/>
                           [Fprog.FunctionalCore]
                           public static class Sample
                           {
                               public static System.DateTime Clock() => System.DateTime.UtcNow;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HiddenTableRows_Reports()
    {
        // C1 to C5 and C7 of the 2026-11-28 review: members whose result follows the local time zone, the machine's
        // time-zone database or the processor, without naming them.
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public static class Clock
                           {
                               public static DateTimeOffset WithOffset(DateTime time) => new {|FP0102:DateTimeOffset|}(time);

                               public static DateTimeOffset Converted(DateTime time) => {|FP0102:time|};

                               public static bool IsSummerTime(DateTime time) => time.{|FP0102:IsDaylightSavingTime|}();

                               public static DateTime ToUtc(DateTime time) => TimeZoneInfo.{|FP0102:ConvertTimeToUtc|}(time);

                               public static DateTime InVienna(DateTime time) => TimeZoneInfo.{|FP0102:ConvertTimeBySystemTimeZoneId|}(time, "Europe/Vienna");

                               public static DateTime InZone(DateTime time, TimeZoneInfo zone) => TimeZoneInfo.{|FP0102:ConvertTime|}(time, zone);

                               public static bool LowByteFirst() => BitConverter.{|FP0102:IsLittleEndian|};

                               public static string Shared(string text) => string.{|FP0102:Intern|}(text);

                               public static string Joined(int[] values) => string.{|FP0102:Join|}(",", values);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_CultureThatFP0106Reports_NoReport()
    {
        // These calls have an overload with an IFormatProvider or a StringComparison; FP0106 reports them.
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public static class Text
                           {
                               public static int Number(string text) => int.Parse(text);

                               public static string Upper(string text) => text.ToUpper();

                               public static bool Starts(string text) => text.StartsWith("a");
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_ValueHashCodesAndInvariantMembers_NoReport()
    {
        // The member table classes the hash codes of int, Guid and DateTime as total: they are computed from the value.
        return VerifyAsync("""
                           using System;
                           using System.Globalization;

                           [Fprog.FunctionalCore]
                           public static class Values
                           {
                               public static int Hash(int number, Guid id, DateTime day) => number.GetHashCode() ^ id.GetHashCode() ^ day.GetHashCode();

                               public static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

                               public static char Upper(char letter) => char.ToUpperInvariant(letter);

                               public static char Lower(char letter) => char.ToLowerInvariant(letter);

                               public static char Cultured(char letter) => char.ToUpper(letter, CultureInfo.InvariantCulture);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_UriFromAConstantAddress_NoReport()
    {
        // Shared/ConstantMembers.cs runs the Uri constructor on an ASCII address with a built-in scheme other than file:
        // the result reads no platform path rules and no registered parser, so neither hidden input applies.
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public static class Links
                           {
                               public static Uri Home() => new Uri("https://example.com/docs");

                               public static Uri Relative() => new Uri("docs/index.html", UriKind.Relative);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_UriWhoseParsingDependsOnThePlatform_Reports()
    {
        // A leading slash is a file path on Unix and an error on Windows; a custom scheme can be registered; a
        // non-ASCII host goes through the platform's IDN mapping; text from a parameter can be any of these.
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public static class Links
                           {
                               public static Uri Given(string text) => new {|FP0102:Uri|}(text);

                               public static Uri Path() => new {|FP0102:Uri|}("/etc/hosts");

                               public static Uri Custom() => new {|FP0102:Uri|}("myapp://open");

                               public static Uri International() => new {|FP0102:Uri|}("https://bücher.example");
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_UriFromABaseAndRelativeText_Reports()
    {
        // The text of new Uri(baseUri, relativeUri) can be an absolute address of its own, and its scheme's parser comes
        // from the process-wide UriParser registry. Measured 2026-12-04 with SDK 11.0.100 on linux-x64 and osx-arm64:
        // with a parser registered for probe-reg (DontCompressPath | NoFragment), "probe-reg://h/a/../b#frag" became
        // probe-reg://h/a/../b%23frag; the same text under an unregistered scheme became probe-unreg://h/b#frag.
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public static class Links
                           {
                               public static Uri Resolve(Uri site, string path) => new {|FP0102:Uri|}(site, path);

                               public static Uri ResolveUnescaped(Uri site, string path) => new {|FP0102:Uri|}(site, path, true);

                               public static Uri ResolveTargetTyped(Uri site, string path)
                               {
                                   Uri page = {|FP0102:new|}(site, path);
                                   return page;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_UriFromABaseAndAParsedUri_NoReport()
    {
        // new Uri(baseUri, relativeUri) over two Uri values parses no text, so it reads no registered parser: the
        // probe got the relative Uri's own address back for both schemes. FP0302 reports the constructor as partial.
        return VerifyAsync("""
                           using System;

                           [Fprog.FunctionalCore]
                           public static class Links
                           {
                               public static Uri Resolve(Uri site, Uri path) => new Uri(site, path);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_DateFormatsWithoutZoneOrClock_NoReport()
    {
        // The fifth column of the member table: formatting with a constant format without z, K or U reads no zone,
        // and exact parsing with the full year and no zone, or with AssumeUniversal and AdjustToUniversal, reads
        // neither the clock nor the local zone. An offset in the text keeps a DateTimeOffset away from the local zone.
        return VerifyAsync("""
                           using System;
                           using System.Globalization;

                           [Fprog.FunctionalCore]
                           public static class Dates
                           {
                               public static string Day(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                               public static string Short(DateTime day) => day.ToString("d", CultureInfo.InvariantCulture);

                               public static string Sortable(DateTime day) => day.ToString("u", CultureInfo.InvariantCulture);

                               public static DateTime? Parsed(string text)
                                   => DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

                               public static DateTime? Either(string text)
                                   => DateTime.TryParseExact(text, new[] { "yyyy-MM-dd", "yyyyMMdd HH:mm" }, CultureInfo.InvariantCulture,
                                       DateTimeStyles.AllowWhiteSpaces, out var day) ? day : null;

                               public static DateTime? Utc(string text)
                                   => DateTime.TryParseExact(text, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture,
                                       DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var day) ? day : null;

                               public static DateTimeOffset? Stamp(string text)
                                   => DateTimeOffset.TryParseExact(text, "yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;

                               public static DateTimeOffset? Universal(string text)
                                   => DateTimeOffset.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_DateFormatsThatReadTheZoneOrTheClock_Reports()
    {
        // K, z and U read the local zone when formatting; a format without the full year takes the date or the century
        // from the clock or the calendar; Z, AssumeLocal and AssumeUniversal without AdjustToUniversal convert to local
        // time; a DateTimeOffset without an offset in the text takes the local one.
        return VerifyAsync("""
                           using System;
                           using System.Globalization;

                           [Fprog.FunctionalCore]
                           public static class Dates
                           {
                               public static string RoundTrip(DateTime day) => day.{|FP0102:ToString|}("o", CultureInfo.InvariantCulture);

                               public static string Offset(DateTime day) => day.{|FP0102:ToString|}("HH:mm zzz", CultureInfo.InvariantCulture);

                               public static string Culture(DateTime day, CultureInfo culture) => day.{|FP0102:ToString|}("yyyy-MM-dd", culture);

                               public static string Given(DateTime day, string format) => day.{|FP0102:ToString|}(format, CultureInfo.InvariantCulture);

                               public static DateTime? Time(string text)
                                   => DateTime.{|FP0102:TryParseExact|}(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

                               public static DateTime? TwoDigits(string text)
                                   => DateTime.{|FP0102:TryParseExact|}(text, "yy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

                               public static DateTime? Zulu(string text)
                                   => DateTime.{|FP0102:TryParseExact|}(text, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

                               public static DateTime? Assumed(string text)
                                   => DateTime.{|FP0102:TryParseExact|}(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var day) ? day : null;

                               public static DateTimeOffset? Local(string text)
                                   => DateTimeOffset.{|FP0102:TryParseExact|}(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderJoinedOrEnumerated_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Listing
                           {
                               public static string Joined(ImmutableHashSet<string> names) => string.Join(",", {|FP0102:names|});

                               public static string FirstKey(ImmutableDictionary<string, int> prices)
                               {
                                   foreach (var pair in {|FP0102:prices|})
                                       return pair.Key;

                                   return "";
                               }

                               public static int Deconstructed(ImmutableDictionary<string, int> prices)
                               {
                                   var last = 0;
                                   foreach (var (_, price) in {|FP0102:prices|})
                                       last = price;

                                   return last;
                               }
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderLetOutByLinq_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Queries
                           {
                               public static string First(ImmutableHashSet<string> names) => {|FP0102:names|}.First();
                               public static List<string> List(ImmutableHashSet<string> names) => {|FP0102:names|}.ToList();
                               public static string[] Array(ImmutableHashSet<string> names) => {|FP0102:names|}.ToArray();
                               public static ImmutableArray<string> Frozen(ImmutableHashSet<string> names) => {|FP0102:names|}.ToImmutableArray();
                               public static HashSet<string> Copy(ImmutableHashSet<string> names) => {|FP0102:names|}.ToHashSet();
                               public static string Folded(ImmutableHashSet<string> names) => {|FP0102:names|}.Aggregate("", (all, name) => all + name);
                               public static bool Same(ImmutableHashSet<string> names, ImmutableArray<string> list) => {|FP0102:names|}.SequenceEqual(list);
                               public static IEnumerable<string> ByLength(ImmutableHashSet<string> names) => {|FP0102:names|}.OrderBy(name => name.Length);
                               public static int Weighted(ImmutableHashSet<string> names) => {|FP0102:names|}.Select((name, index) => name.Length * index).Sum();
                               public static double Total(ImmutableDictionary<string, double> prices) => {|FP0102:prices|}.Sum(pair => pair.Value);
                               public static string Long(ImmutableHashSet<string> names) => {|FP0102:names|}.Where(name => name.Length > 3).First();
                               public static string Folded(ImmutableHashSet<string> names, StringComparer comparer) => {|FP0102:names|}.Distinct(comparer).First();
                               public static ImmutableArray<string> Sorted(ImmutableHashSet<string> names) => [.. {|FP0102:names|}.Order()];
                               public static ImmutableArray<string> Default(ImmutableHashSet<string> names) => [.. {|FP0102:names|}.Order(Comparer<string>.Default)];
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderSpreadReturnedOrPassedAsSequence_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Passing
                           {
                               public static ImmutableArray<string> Spread(ImmutableHashSet<string> names) => [.. {|FP0102:names|}];
                               public static IEnumerable<string> Returned(ImmutableHashSet<string> names) => {|FP0102:names|};
                               public static List<string> Copied(ImmutableHashSet<string> names) => new({|FP0102:names|});
                               public static ImmutableArray<string> Created(ImmutableHashSet<string> names) => ImmutableArray.CreateRange({|FP0102:names|});
                               public static int Passed(ImmutableHashSet<string> names) => Count({|FP0102:names|});
                               public static int AsSet(ImmutableHashSet<string> names) => Has({|FP0102:names|});

                               public static int Local(ImmutableHashSet<string> names)
                               {
                                   IEnumerable<string> sequence = {|FP0102:names|};
                                   return Count(sequence);
                               }

                               private static int Count(IEnumerable<string> values) => 0;
                               private static int Has(IReadOnlySet<string> values) => values.Contains("a") ? 1 : 0;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderKeysValuesItemsAndBuilders_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Frozen;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Parts
                           {
                               public static string FirstKey(FrozenDictionary<string, int> prices)
                               {
                                   foreach (var key in {|FP0102:prices.Keys|})
                                       return key;

                                   return "";
                               }

                               public static int FirstValue(ImmutableDictionary<string, int> prices) => {|FP0102:prices.Values|}.First();
                               public static string FirstItem(FrozenSet<string> names) => {|FP0102:names.Items|}[0];
                               public static int Position(FrozenSet<string> names) => {|FP0102:names.Items|}.IndexOf("a");
                               public static string Head(FrozenDictionary<string, int> prices) => {|FP0102:prices.Keys|} is [var first, ..] ? first : "";
                               public static ImmutableArray<string> Keys(FrozenDictionary<string, int> prices) => {|FP0102:prices.Keys|};

                               public static string Built(ImmutableHashSet<string> names)
                               {
                                   var builder = names.ToBuilder();
                                   foreach (var name in {|FP0102:builder|})
                                       return name;

                                   return "";
                               }

                               public static bool Moved(ImmutableHashSet<string> names) => {|FP0102:names|}.GetEnumerator().MoveNext();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderKeysOutsideTheStableList_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.Collections.Immutable;
                           using System.Linq;

                           public sealed record Point(int X, int Y);
                           public readonly record struct Named(string Name, int Size);
                           public readonly record struct Hashed(int Size)
                           {
                               public override int GetHashCode() => Size;
                           }

                           [Fprog.FunctionalCore]
                           public static class Keys
                           {
                               public static (int, int) Pair(ImmutableHashSet<(int, int)> pairs) => {|FP0102:pairs|}.First();
                               public static Point Record(ImmutableHashSet<Point> points) => {|FP0102:points|}.First();
                               public static Named Struct(ImmutableHashSet<Named> names) => {|FP0102:names|}.First();
                               public static Hashed Own(ImmutableHashSet<Hashed> values) => {|FP0102:values|}.First();
                               public static double Real(ImmutableHashSet<double> values) => {|FP0102:values|}.First();
                               public static T Generic<T>(ImmutableHashSet<T> values) => {|FP0102:values|}.First();
                               public static List<object> Boxed(ImmutableHashSet<object> values) => {|FP0102:values|}.ToList();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderSortedWithoutComparer_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Sorting
                           {
                               public static ImmutableSortedSet<string> Sorted(ImmutableHashSet<string> names) => {|FP0102:names|}.ToImmutableSortedSet();
                               public static SortedSet<string> Copy(ImmutableHashSet<string> names) => new({|FP0102:names|});
                               public static ImmutableSortedSet<string> Spread(ImmutableHashSet<string> names) => [.. {|FP0102:names|}];
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderThroughConditionalReportsOnce_Reports()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Choice
                           {
                               public static string Pick(bool left, ImmutableHashSet<string> a, ImmutableHashSet<string> b)
                                   => ({|FP0102:left ? a : b|}).First();

                               public static string Either(ImmutableHashSet<string>? a, ImmutableHashSet<string> b)
                                   => ({|FP0102:a ?? b|}).First();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderOfCoreTypesFromReferencedAssembly_Reports()
    {
        const string library = """
                               using System.Collections.Immutable;

                               [Fprog.FunctionalCore]
                               public sealed record Catalog(ImmutableHashSet<string> Names, ImmutableHashSet<int> Codes);

                               public readonly record struct Code(int Value);
                               """;
        return FpAnalyzerTestHost.VerifyRuleWithReferenceAssemblyAsync("FP0102", """
                                                                                 using System.Collections.Immutable;
                                                                                 using System.Linq;

                                                                                 [Fprog.FunctionalCore]
                                                                                 public static class Reader
                                                                                 {
                                                                                     public static string Name(Catalog catalog) => {|FP0102:catalog.Names|}.First();
                                                                                     public static int Code(Catalog catalog) => catalog.Codes.First();
                                                                                     public static Code Struct(ImmutableHashSet<Code> codes) => {|FP0102:codes|}.First();
                                                                                 }
                                                                                 """, library, testContext.CancellationToken);
    }

    [TestMethod]
    public Task FP0102_HashOrderMembershipAndSize_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Frozen;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Lookup
                           {
                               public static bool Has(ImmutableHashSet<string> names, string name) => names.Contains(name);
                               public static int Size(ImmutableHashSet<string> names) => names.IsEmpty ? 0 : names.Count;
                               public static bool Key(ImmutableDictionary<string, int> prices) => prices.ContainsKey("a") && prices.Keys.Contains("b");
                               public static int Price(ImmutableDictionary<string, int> prices) => prices.TryGetValue("a", out var price) ? price : prices.GetValueOrDefault("b");
                               public static int Frozen(FrozenDictionary<string, int> prices) => prices.Keys.Length + (prices.Values.Contains(1) ? 1 : 0);
                               public static bool Item(FrozenSet<string> names) => names.Items.Contains("a") && !names.Items.IsEmpty;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderOwnSetAlgebraAndSetComparison_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Generic;
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Sets
                           {
                               public static ImmutableHashSet<string> Both(ImmutableHashSet<string> a, ImmutableHashSet<string> b)
                                   => a.Union(b).Intersect(b).Except(a).SymmetricExcept(b);

                               public static bool Compare(ImmutableHashSet<string> a, ImmutableHashSet<string> b, HashSet<string> c)
                                   => a.SetEquals(b) || a.IsSubsetOf(b) || a.IsProperSupersetOf(b) || a.Overlaps(b) || c.SetEquals(a);

                               public static ImmutableDictionary<string, int> Merged(ImmutableDictionary<string, int> a, ImmutableDictionary<string, int> b)
                                   => a.SetItems(b).RemoveRange(b.Keys);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderIntoAnotherHashOrderedCollection_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Frozen;
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public static class Conversions
                           {
                               public static ImmutableHashSet<string> Set(ImmutableHashSet<string> names) => names.ToImmutableHashSet();
                               public static FrozenSet<string> Frozen(ImmutableHashSet<string> names) => names.ToFrozenSet();
                               public static ImmutableDictionary<string, int> Lengths(ImmutableHashSet<string> names) => names.ToImmutableDictionary(name => name, name => name.Length);
                               public static FrozenDictionary<string, int> FrozenLengths(ImmutableHashSet<string> names) => names.ToFrozenDictionary(name => name, name => name.Length);
                               public static ImmutableHashSet<string> Range(FrozenSet<string> names) => ImmutableHashSet.CreateRange(names.Items);
                               public static ImmutableHashSet<string> Spread(ImmutableHashSet<string> names) => [.. names];
                               public static ImmutableHashSet<string> Rebuilt(ImmutableHashSet<string> names) => names.ToBuilder().ToImmutable();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderIntoSortedCollectionWithComparer_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Sorting
                           {
                               public static ImmutableSortedSet<string> Sorted(ImmutableHashSet<string> names) => names.ToImmutableSortedSet(StringComparer.Ordinal);
                               public static ImmutableSortedSet<string> Range(ImmutableHashSet<string> names) => ImmutableSortedSet.CreateRange(StringComparer.Ordinal, names);
                               public static SortedSet<string> Copy(ImmutableHashSet<string> names) => new(names, StringComparer.Ordinal);
                               public static ImmutableSortedSet<string> Spread(ImmutableHashSet<string> names) => [with(StringComparer.Ordinal), .. names];
                               public static ImmutableSortedSet<string> Union(ImmutableSortedSet<string> sorted, ImmutableHashSet<string> names) => sorted.Union(names);
                               public static ImmutableSortedSet<int> Lengths(ImmutableHashSet<string> names) => names.Select(name => name.Length).ToImmutableSortedSet();

                               public static ImmutableSortedDictionary<string, int> Map(ImmutableDictionary<string, int> prices)
                                   => prices.ToImmutableSortedDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderAggregates_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Aggregates
                           {
                               public static bool Any(ImmutableHashSet<string> names) => names.Any() && names.All(name => name.Length > 0);
                               public static long Count(ImmutableHashSet<string> names) => names.Count(name => name.Length > 2) + names.LongCount();
                               public static bool Contains(ImmutableHashSet<string> names) => Enumerable.Contains(names, "a");
                               public static int Extremes(ImmutableHashSet<string> names) => names.Min(name => name.Length) + names.Max(name => name.Length);
                               public static int Sum(ImmutableDictionary<string, int> prices) => prices.Sum(pair => pair.Value);
                               public static decimal Money(ImmutableDictionary<string, decimal> prices) => prices.Values.Sum();
                               public static long? Optional(ImmutableDictionary<string, long?> prices) => prices.Values.Sum();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderSortedByOrdinalOrNonStringComparison_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Ordered
                           {
                               public static ImmutableArray<string> Names(ImmutableHashSet<string> names) => [.. names.Order(StringComparer.Ordinal)];
                               public static ImmutableArray<string> Descending(ImmutableHashSet<string> names) => [.. names.OrderDescending(StringComparer.Ordinal)];
                               public static ImmutableArray<string> Query(ImmutableHashSet<string> names) => [.. names.OrderBy(name => name, StringComparer.Ordinal)];
                               public static ImmutableArray<int> Prices(ImmutableDictionary<string, int> prices) => [.. prices.Values.Order()];
                               public static string Joined(ImmutableHashSet<string> names) => string.Join(",", names.Order(StringComparer.Ordinal));
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderDictionaryOrderedByItsKey_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class ByKey
                           {
                               public static string FirstKey(ImmutableDictionary<string, int> prices)
                               {
                                   foreach (var pair in prices.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                                       return pair.Key;

                                   return "";
                               }

                               public static ImmutableArray<int> Values(FrozenDictionary<string, int> prices)
                                   => [.. prices.OrderByDescending(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value)];
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderDictionaryOrderedByAnotherKey_Reports()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Generic;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class ByOther
                           {
                               public static string Culture(ImmutableDictionary<string, int> prices) => {|FP0102:prices|}.OrderBy(pair => pair.Key).First().Key;
                               public static string Value(ImmutableDictionary<string, int> prices) => {|FP0102:prices|}.OrderBy(pair => pair.Value).First().Key;

                               public static string Renamed(ImmutableDictionary<string, int> prices)
                                   => {|FP0102:prices|}.Select(pair => KeyValuePair.Create(pair.Key.ToUpperInvariant(), pair.Value))
                                       .OrderBy(pair => pair.Key, StringComparer.Ordinal).First().Key;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderChainEndsOrderFree_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Chains
                           {
                               public static int Selected(ImmutableHashSet<string> names) => names.Select(name => name.Length).Sum();
                               public static int Filtered(ImmutableHashSet<string> names) => names.Where(name => name.Length > 2).Count();
                               public static bool Flattened(ImmutableHashSet<string> names) => names.SelectMany(name => name.ToCharArray()).Any(letter => letter == 'a');
                               public static int Typed(ImmutableHashSet<object> values) => values.OfType<string>().Count() + values.Cast<object>().Count();
                               public static int Unique(ImmutableHashSet<string> names) => names.Select(name => name.Length).Distinct().Max();
                               public static ImmutableHashSet<int> Lengths(ImmutableHashSet<string> names) => names.Select(name => name.Length).ToImmutableHashSet();
                               public static ImmutableArray<string> Sorted(ImmutableHashSet<string> names)
                                   => [.. names.Where(name => name.Length > 2).Order(StringComparer.Ordinal)];
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderSecondSequenceOfExceptAndIntersect_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;
                           using System.Linq;

                           [Fprog.FunctionalCore]
                           public static class Filters
                           {
                               public static ImmutableArray<string> Kept(ImmutableArray<string> names, ImmutableHashSet<string> excluded)
                                   => [.. names.Except(excluded)];

                               public static ImmutableArray<string> Shared(ImmutableArray<string> names, ImmutableHashSet<string> known)
                                   => [.. names.Intersect(known)];
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderOfStableKeys_NoReport()
    {
        return VerifyAsync("""
                           using System;
                           using System.Collections.Frozen;
                           using System.Collections.Immutable;
                           using System.Linq;

                           public enum Color { Red, Green }
                           public readonly record struct Cell(int Row, int Column);
                           public readonly record struct Tagged(Color Color, Cell Cell, long? Weight);

                           [Fprog.FunctionalCore]
                           public static class Stable
                           {
                               public static int Sum(ImmutableHashSet<int> values)
                               {
                                   var sum = 0;
                                   foreach (var value in values)
                                       sum = value;

                                   return sum;
                               }

                               public static string Names(ImmutableDictionary<int, string> names) => string.Join(",", names.Values);
                               public static Color First(ImmutableHashSet<Color> colors) => colors.First();
                               public static ImmutableArray<Guid> Ids(FrozenSet<Guid> ids) => [.. ids.Items];
                               public static long Last(ImmutableHashSet<long> values) => values.Last();
                               public static char Letter(ImmutableHashSet<char> letters) => letters.First();
                               public static bool Flag(ImmutableHashSet<bool> flags) => flags.First();
                               public static byte Small(ImmutableHashSet<byte> values) => values.First();
                               public static int? Optional(ImmutableHashSet<int?> values) => values.First();
                               public static Cell Cell(ImmutableHashSet<Cell> cells) => cells.First();
                               public static Tagged Tag(ImmutableHashSet<Tagged> tags) => tags.First();
                               public static T Kind<T>(ImmutableHashSet<T> kinds) where T : struct, Enum => kinds.First();
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderKeptAsItsOwnType_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           [Fprog.FunctionalCore]
                           public sealed class Holder(ImmutableHashSet<string> names)
                           {
                               private readonly ImmutableHashSet<string> kept = names;

                               public ImmutableHashSet<string> Names => kept;
                               public ImmutableHashSet<string> Same() => Pass(kept);
                               public object Boxed() => kept;
                               public bool Equal(ImmutableHashSet<string> other) => kept == other || kept.Equals(other);
                               public string Text() => $"{kept.Count} names";

                               private static ImmutableHashSet<string> Pass(ImmutableHashSet<string> values) => values;
                           }
                           """);
    }

    [TestMethod]
    public Task FP0102_HashOrderOutsideCore_NoReport()
    {
        return VerifyAsync("""
                           using System.Collections.Immutable;

                           public static class Shell
                           {
                               public static string Joined(ImmutableHashSet<string> names) => string.Join(",", names);
                           }
                           """);
    }

    private Task VerifyAsync(string source)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0102", source, testContext.CancellationToken);
    }
}
