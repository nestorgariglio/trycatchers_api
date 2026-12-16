namespace TryCatchers.Domain.Appointments;

/// <summary>
/// Builds the list of bookable start times for one professional, one service and one date,
/// implementing ERS rules RN-03 (the appointment must fit inside a single open shift),
/// RN-04 (past start times are excluded) and RN-14 (starts are flexible, so no dead gaps are
/// left behind when appointments of different durations are chained).
/// </summary>
public static class AvailabilitySlotGenerator
{
    /// <summary>
    /// Default granularity offered to the frontend. RN-14 leaves the grid to the UI, so this is a
    /// parameter rather than a hardcoded rule: changing it never changes what the API accepts.
    /// </summary>
    public const int DefaultStepMinutes = 5;

    /// <param name="shifts">Open shifts of the requested day, already filtered by <c>isOpen</c>.</param>
    /// <param name="busyIntervals">Appointments in <c>Pending</c> or <c>Completed</c> state for that professional and date.</param>
    /// <param name="durationMinutes">Duration of the requested service; the backend never trusts a client-supplied end time.</param>
    /// <param name="earliestStart">Earliest allowed start, used to drop past times on the current business day.</param>
    /// <param name="stepMinutes">Granularity of the offered starts.</param>
    /// <returns>Distinct start times in ascending order, each fitting entirely inside one shift.</returns>
    public static IReadOnlyList<TimeOnly> Generate(
        IReadOnlyList<TimeRange> shifts,
        IReadOnlyList<TimeRange> busyIntervals,
        int durationMinutes,
        TimeOnly? earliestStart = null,
        int stepMinutes = DefaultStepMinutes)
    {
        ArgumentNullException.ThrowIfNull(shifts);
        ArgumentNullException.ThrowIfNull(busyIntervals);

        if (durationMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationMinutes),
                durationMinutes,
                "The service duration must be greater than zero.");
        }

        if (stepMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stepMinutes),
                stepMinutes,
                "The step between offered starts must be greater than zero.");
        }

        var candidates = new SortedSet<int>();

        foreach (var shift in shifts)
        {
            var shiftStart = ToMinutes(shift.Start);
            var shiftEnd = ToMinutes(shift.End);

            // Grid anchored at the shift opening time.
            for (var start = shiftStart; start + durationMinutes <= shiftEnd; start += stepMinutes)
            {
                candidates.Add(start);
            }

            // RN-14: the minute freed by an existing appointment is a valid start even when it is
            // not aligned to the grid (for example 09:20 after a 20 minute service).
            foreach (var busy in busyIntervals)
            {
                var freed = ToMinutes(busy.End);
                if (freed >= shiftStart && freed + durationMinutes <= shiftEnd)
                {
                    candidates.Add(freed);
                }
            }
        }

        var earliestAllowed = earliestStart is { } value ? ToMinutes(value) : int.MinValue;
        var slots = new List<TimeOnly>();

        foreach (var start in candidates)
        {
            if (start < earliestAllowed)
            {
                continue;
            }

            var candidate = new TimeRange(FromMinutes(start), FromMinutes(start + durationMinutes));
            if (OverlapRules.OverlapsAny(candidate, busyIntervals))
            {
                continue;
            }

            slots.Add(candidate.Start);
        }

        return slots;
    }

    private static int ToMinutes(TimeOnly time) => (time.Hour * 60) + time.Minute;

    private static TimeOnly FromMinutes(int minutes) => new(minutes / 60, minutes % 60);
}
