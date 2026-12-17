namespace TryCatchers.Domain.Appointments;

/// <summary>
/// Business-local time helpers. Every "today", "now" and start-of-appointment comparison is
/// evaluated in the timezone configured in <c>business_settings</c> (RN-04 and RN-08), never
/// against the server's local clock.
/// </summary>
public static class BusinessTime
{
    /// <summary>
    /// Returns the current date in the business timezone.
    /// </summary>
    public static DateOnly Today(DateTime utcNow, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        return DateOnly.FromDateTime(ToBusinessLocal(utcNow, timeZone));
    }

    /// <summary>
    /// Earliest start time still allowed today, rounded up to the next full minute so a slot
    /// whose minute already began is never offered as future. Returns <c>null</c> when the
    /// rounded time reaches midnight (no slot left today).
    /// </summary>
    public static TimeOnly? EarliestStartForToday(DateTime utcNow, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        var localNow = ToBusinessLocal(utcNow, timeZone);
        var totalMinutes = (localNow.Hour * 60) + localNow.Minute;

        if (localNow.Second > 0 || localNow.Millisecond > 0)
        {
            totalMinutes++;
        }

        if (totalMinutes >= 24 * 60)
        {
            return null;
        }

        return TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(totalMinutes));
    }

    /// <summary>
    /// Converts a business-local date and time to the corresponding UTC instant.
    /// </summary>
    public static DateTime ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        var local = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
    }

    private static DateTime ToBusinessLocal(DateTime utcNow, TimeZoneInfo timeZone)
    {
        var utc = utcNow.Kind switch
        {
            DateTimeKind.Utc => utcNow,
            DateTimeKind.Local => utcNow.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)
        };

        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
    }
}
