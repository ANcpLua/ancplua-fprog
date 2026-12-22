using System;

namespace Demo.Fp0102_TimeZoneBehindConversion;

// The shell passes the time with its offset and the zone it looked up; nothing reads the machine's zone.
[Fprog.FunctionalCore]
public static class Clock
{
    // C1
    public static DateTimeOffset WithOffset(DateTimeOffset time) => time;

    // C2
    public static DateTimeOffset Converted(DateTimeOffset time) => time;

    // C3
    public static bool IsSummerTime(DateTimeOffset time, TimeZoneInfo zone) => zone.IsDaylightSavingTime(time);

    // C4
    public static DateTime ToUtc(DateTimeOffset time) => time.UtcDateTime;

    // C5: the shell looks the zone up once.
    public static DateTimeOffset InVienna(DateTimeOffset time, TimeZoneInfo vienna) => TimeZoneInfo.ConvertTime(time, vienna);
}
