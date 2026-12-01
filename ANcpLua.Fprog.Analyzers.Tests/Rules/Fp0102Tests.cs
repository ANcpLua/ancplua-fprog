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
    public Task FP0102_HiddenPlatformMember_Reports(string expression)
    {
        return VerifyAsync($$"""
                             using System;
                             using System.Globalization;

                             [Fprog.FunctionalCore]
                             public static class Sample
                             {
                                 public static object Test(DateTime date, DateTimeOffset offset, string zone) => {{expression}};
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

    private Task VerifyAsync(string source)
    {
        return FpAnalyzerTestHost.VerifyRuleAsync("FP0102", source, testContext.CancellationToken);
    }
}
