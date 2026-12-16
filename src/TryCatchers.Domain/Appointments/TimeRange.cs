namespace TryCatchers.Domain.Appointments;

/// <summary>
/// A half-open wall-clock interval <c>[Start, End)</c> expressed in the business timezone.
/// Intervals never cross midnight: <see cref="End"/> must always be later than <see cref="Start"/>,
/// matching the ERS rule that rejects shifts where <c>openTime &gt;= closeTime</c>.
/// </summary>
public readonly record struct TimeRange
{
    public TimeRange(TimeOnly start, TimeOnly end)
    {
        if (end <= start)
        {
            throw new ArgumentOutOfRangeException(
                nameof(end),
                end,
                "The end time must be later than the start time.");
        }

        Start = start;
        End = end;
    }

    public TimeOnly Start { get; }

    public TimeOnly End { get; }

    public int DurationMinutes => (int)(End - Start).TotalMinutes;

    /// <summary>
    /// Returns <c>true</c> when <paramref name="other"/> fits completely inside this interval.
    /// </summary>
    public bool Contains(TimeRange other) => other.Start >= Start && other.End <= End;
}
