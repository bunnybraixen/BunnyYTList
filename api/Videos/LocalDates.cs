namespace BunnyYTList.Api.Videos;

// The user thinks in days of Chile, but the database stores UTC.
public static class LocalDates
{
    private static readonly TimeZoneInfo Santiago = TimeZoneInfo.FindSystemTimeZoneById("America/Santiago");

    public static DateTime StartOfDayUtc(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);

        // When summer time starts in Chile, the clock jumps from 23:59 to 01:00: that midnight does not exist.
        if (Santiago.IsInvalidTime(midnight))
            midnight = midnight.AddHours(1);

        return TimeZoneInfo.ConvertTimeToUtc(midnight, Santiago);
    }
}
