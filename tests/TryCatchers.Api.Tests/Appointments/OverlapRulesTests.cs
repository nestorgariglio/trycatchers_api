using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Appointments;

public class OverlapRulesTests
{
    private static TimeRange Range(string start, string end) =>
        new(TimeOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture),
            TimeOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Overlaps_ReturnsFalse_WhenIntervalsOnlyTouch()
    {
        Assert.False(OverlapRules.Overlaps(Range("09:00", "09:20"), Range("09:20", "09:40")));
        Assert.False(OverlapRules.Overlaps(Range("09:20", "09:40"), Range("09:00", "09:20")));
    }

    [Fact]
    public void Overlaps_ReturnsFalse_WhenIntervalsAreDisjoint()
    {
        Assert.False(OverlapRules.Overlaps(Range("09:00", "09:20"), Range("11:00", "12:00")));
    }

    [Fact]
    public void Overlaps_ReturnsTrue_WhenIntervalsPartiallyOverlap()
    {
        Assert.True(OverlapRules.Overlaps(Range("09:10", "09:30"), Range("09:00", "09:20")));
        Assert.True(OverlapRules.Overlaps(Range("08:50", "09:05"), Range("09:00", "09:20")));
    }

    [Fact]
    public void Overlaps_ReturnsTrue_WhenOneIntervalContainsTheOther()
    {
        Assert.True(OverlapRules.Overlaps(Range("09:00", "10:00"), Range("09:15", "09:30")));
        Assert.True(OverlapRules.Overlaps(Range("09:15", "09:30"), Range("09:00", "10:00")));
    }

    [Fact]
    public void Overlaps_ReturnsTrue_WhenIntervalsAreIdentical()
    {
        Assert.True(OverlapRules.Overlaps(Range("09:00", "09:20"), Range("09:00", "09:20")));
    }

    [Fact]
    public void OverlapsAny_ReturnsTrue_WhenAnyExistingIntervalCollides()
    {
        var candidate = Range("09:30", "09:50");
        var existing = new[]
        {
            Range("08:00", "08:30"),
            Range("09:40", "10:00")
        };

        Assert.True(OverlapRules.OverlapsAny(candidate, existing));
    }

    [Fact]
    public void OverlapsAny_ReturnsFalse_WhenCandidateFitsBetweenExistingIntervals()
    {
        var candidate = Range("09:20", "09:40");
        var existing = new[]
        {
            Range("08:00", "09:20"),
            Range("09:40", "10:00")
        };

        Assert.False(OverlapRules.OverlapsAny(candidate, existing));
    }

    [Fact]
    public void TimeRange_Throws_WhenEndIsNotAfterStart()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Range("10:00", "10:00"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Range("11:00", "10:00"));
    }
}
