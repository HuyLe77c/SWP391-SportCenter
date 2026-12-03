namespace SportsCenterManagement.Infrastructure.Scheduling;

/// <summary>
/// The centre operates in Asia/Ho_Chi_Minh (UTC+7, no daylight saving) while every
/// timestamp is stored in UTC, so local calendar days and the opening window have to be
/// converted in exactly one place.
/// </summary>
internal static class CentreTime
{
    public const int UtcOffsetHours = 7;
    public const int OperatingStartHour = 6;
    public const int OperatingEndHour = 22;

    public static TimeSpan Offset => TimeSpan.FromHours(UtcOffsetHours);

    public static DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(utc.Add(Offset));

    public static DateTime LocalDayStartUtc(DateOnly date)
        => DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue) - Offset, DateTimeKind.Utc);

    public static DateTime WindowStartUtc(DateOnly date)
        => LocalDayStartUtc(date).AddHours(OperatingStartHour);

    public static DateTime WindowEndUtc(DateOnly date)
        => LocalDayStartUtc(date).AddHours(OperatingEndHour);

    /// <summary>
    /// True when the whole interval sits inside one local opening day. A session that
    /// crosses midnight is outside the published availability, so it is refused too.
    /// </summary>
    public static bool IsWithinWindow(DateTime startUtc, DateTime endUtc)
    {
        var startDate = LocalDate(startUtc);
        return startDate == LocalDate(endUtc)
            && startUtc >= WindowStartUtc(startDate)
            && endUtc <= WindowEndUtc(startDate);
    }
}
