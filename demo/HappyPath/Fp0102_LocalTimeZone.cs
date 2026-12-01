using System;
using System.Globalization;

namespace Demo.Fp0102_LocalTimeZone;

[Fprog.FunctionalCore]
public static class Schedule
{
    public static TimeSpan Offset(TimeZoneInfo zone) => zone.BaseUtcOffset;
    public static DateTimeOffset Local(DateTimeOffset utc, TimeZoneInfo zone) => TimeZoneInfo.ConvertTime(utc, zone);
    public static string CultureName(CultureInfo culture) => culture.Name;
}
