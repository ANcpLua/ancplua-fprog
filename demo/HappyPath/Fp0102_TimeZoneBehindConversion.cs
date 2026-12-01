using System;

namespace Demo.Fp0102_TimeZoneBehindConversion;

// The shell passes the time with its offset and the zone; nothing reads the machine's zone.
[Fprog.FunctionalCore]
public static class Clock
{
    public static DateTimeOffset WithOffset(DateTimeOffset time) => time;

    public static TimeSpan Offset(DateTimeOffset time) => time.Offset;

    public static bool IsSummerTime(DateTimeOffset time, TimeZoneInfo zone) => zone.IsDaylightSavingTime(time);

    public static DateTimeOffset ToUtc(DateTimeOffset time) => time.ToUniversalTime();

    public static DateTimeOffset InZone(DateTimeOffset time, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(time, zone);
}
