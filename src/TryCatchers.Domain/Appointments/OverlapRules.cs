namespace TryCatchers.Domain.Appointments;

/// <summary>
/// Implements ERS rule RN-01: two appointments for the same professional on the same date overlap
/// when <c>candidateStart &lt; existingEnd &amp;&amp; candidateEnd &gt; existingStart</c>.
/// Intervals are half-open, so touching intervals such as <c>09:00-09:20</c> and <c>09:20-09:40</c>
/// do not overlap and both remain bookable.
/// </summary>
public static class OverlapRules
{
    public static bool Overlaps(TimeRange candidate, TimeRange existing) =>
        candidate.Start < existing.End && candidate.End > existing.Start;

    public static bool OverlapsAny(TimeRange candidate, IEnumerable<TimeRange> existingIntervals) =>
        existingIntervals.Any(existing => Overlaps(candidate, existing));
}
