using System.Globalization;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Appointments;

public class AvailabilitySlotGeneratorTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static TimeRange Range(string start, string end) =>
        new(TimeOnly.Parse(start, Invariant), TimeOnly.Parse(end, Invariant));

    private static List<string> Generate(
        IReadOnlyList<TimeRange> shifts,
        IReadOnlyList<TimeRange> busy,
        int durationMinutes,
        string? earliestStart = null,
        int stepMinutes = AvailabilitySlotGenerator.DefaultStepMinutes) =>
        AvailabilitySlotGenerator
            .Generate(shifts, busy, durationMinutes, Parse(earliestStart), stepMinutes)
            .Select(slot => slot.ToString("HH:mm", Invariant))
            .ToList();

    private static TimeOnly? Parse(string? value) =>
        value is null ? null : TimeOnly.Parse(value, Invariant);

    [Fact]
    public void Generate_ReturnsStartsOnTheStepGrid_WhenNothingIsBooked()
    {
        var slots = Generate([Range("09:00", "10:00")], [], 20);

        Assert.Equal(new[] {"09:00", "09:05", "09:10", "09:15", "09:20", "09:25", "09:30", "09:35", "09:40"}, slots);
    }

    [Fact]
    public void Generate_ExcludesSlotsThatWouldOverlapAnExistingAppointment()
    {
        var slots = Generate([Range("09:00", "10:00")], [Range("09:00", "09:20")], 20);

        Assert.Equal(new[] {"09:20", "09:25", "09:30", "09:35", "09:40"}, slots);
    }

    [Fact]
    public void Generate_OffersTheExactFreedMinute_WhenAnAppointmentEndsOffTheGrid()
    {
        var slots = Generate([Range("09:00", "10:00")], [Range("09:02", "09:22")], 20);

        Assert.Equal(new[] {"09:22", "09:25", "09:30", "09:35", "09:40"}, slots);
        Assert.DoesNotContain("09:20", slots);
    }

    [Fact]
    public void Generate_LeavesNoDeadGap_WhenAppointmentsOfDifferentDurationsChain()
    {
        var slots = Generate([Range("09:00", "10:00")], [Range("09:00", "09:20")], 30);

        Assert.Equal(new[] {"09:20", "09:25", "09:30"}, slots);
        Assert.DoesNotContain("09:35", slots);
    }

    [Fact]
    public void Generate_NeverReturnsASlotThatCrossesTheGapBetweenShifts()
    {
        var slots = Generate([Range("09:00", "12:00"), Range("14:00", "18:00")], [], 60);

        Assert.Contains("11:00", slots);
        Assert.DoesNotContain("11:05", slots);
        Assert.DoesNotContain("13:00", slots);
        Assert.Contains("14:00", slots);
        Assert.Equal(62, slots.Count);
    }

    [Fact]
    public void Generate_ReturnsSlotsSortedAscending_RegardlessOfShiftOrder()
    {
        var slots = Generate([Range("14:00", "15:00"), Range("09:00", "10:00")], [], 50);

        Assert.Equal(new[] {"09:00", "09:05", "09:10", "14:00", "14:05", "14:10"}, slots);
    }

    [Fact]
    public void Generate_ExcludesSlotsBeforeTheEarliestAllowedStart()
    {
        var slots = Generate([Range("09:00", "10:00")], [], 20, earliestStart: "09:30");

        Assert.Equal(new[] {"09:30", "09:35", "09:40"}, slots);
    }

    [Fact]
    public void Generate_KeepsASlotThatStartsExactlyAtTheEarliestAllowedStart()
    {
        var slots = Generate([Range("09:00", "10:00")], [], 20, earliestStart: "09:32");

        Assert.Equal(new[] {"09:35", "09:40"}, slots);
    }

    [Fact]
    public void Generate_ReturnsEmpty_WhenTheDayIsClosed()
    {
        Assert.Empty(Generate([], [], 20));
    }

    [Fact]
    public void Generate_ReturnsEmpty_WhenTheServiceDoesNotFitInAnyShift()
    {
        Assert.Empty(Generate([Range("09:00", "09:30")], [], 45));
    }

    [Fact]
    public void Generate_ReturnsEmpty_WhenEverySlotIsInThePast()
    {
        Assert.Empty(Generate([Range("09:00", "10:00")], [], 20, earliestStart: "10:00"));
    }

    [Fact]
    public void Generate_Throws_WhenDurationIsNotPositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Generate([Range("09:00", "10:00")], [], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Generate([Range("09:00", "10:00")], [], -15));
    }

    [Fact]
    public void Generate_Throws_WhenStepIsNotPositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Generate([Range("09:00", "10:00")], [], 20, stepMinutes: 0));
    }
}
