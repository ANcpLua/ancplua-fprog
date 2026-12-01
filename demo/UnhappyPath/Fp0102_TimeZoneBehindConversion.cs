using System;

namespace Demo.Fp0102_TimeZoneBehindConversion;

// Each result follows the time zone of the machine.
// For 2026-07-01 12:00 the offset is 02:00 with TZ=Europe/Vienna and 00:00 with TZ=UTC.
[Fprog.FunctionalCore]
public static class Clock
{
    // C1
    public static DateTimeOffset WithOffset(DateTime time) => new DateTimeOffset(time); // expect: FP0102

    // C2: the same conversion, implicit.
    public static DateTimeOffset Converted(DateTime time) => time; // expect: FP0102

    // C3
    public static bool IsSummerTime(DateTime time) => time.IsDaylightSavingTime(); // expect: FP0102

    // C4: also ArgumentException for a local time in the gap of a daylight saving change.
    public static DateTime ToUtc(DateTime time) => TimeZoneInfo.ConvertTimeToUtc(time); // expect: FP0102, FP0302

    // C5: reads the machine's time-zone database, and throws for an unknown id.
    public static DateTime InVienna(DateTime time) => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(time, "Europe/Vienna"); // expect: FP0102, FP0302
}
