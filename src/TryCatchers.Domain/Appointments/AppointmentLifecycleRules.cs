namespace TryCatchers.Domain.Appointments;

/// <summary>
/// State-transition rules for booked appointments. RN-06 allows completing only a
/// <c>Pending</c> appointment; RN-08 allows cancelling only a <c>Pending</c> appointment,
/// and a <c>Client</c> only within the configured notice window and before it starts.
/// </summary>
public static class AppointmentLifecycleRules
{
    public static bool CanComplete(AppointmentStatus status) =>
        status == AppointmentStatus.Pending;

    public static bool CanCancel(AppointmentStatus status) =>
        status == AppointmentStatus.Pending;

    public static bool CanCancelByClient(
        AppointmentStatus status,
        DateOnly date,
        TimeOnly startTime,
        DateTime utcNow,
        int minCancellationHours,
        TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        if (status != AppointmentStatus.Pending)
        {
            return false;
        }

        var startUtc = BusinessTime.ToUtc(date, startTime, timeZone);
        var requiredNotice = TimeSpan.FromHours(Math.Max(0, minCancellationHours));

        return startUtc > utcNow && startUtc - utcNow >= requiredNotice;
    }
}
