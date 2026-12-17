using TryCatchers.Domain.Appointments;
using Xunit;

namespace TryCatchers.Api.Tests.Appointments;

public class BusinessTimeTests
{
    private static readonly TimeZoneInfo BuenosAires =
        TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    [Fact]
    public void Today_UsesBusinessTimeZoneAcrossDayBoundary()
    {
        // 01:00 UTC is still 22:00 of the previous day in Buenos Aires (UTC-3).
        var utcNow = new DateTime(2026, 12, 16, 1, 0, 0, DateTimeKind.Utc);

        var today = BusinessTime.Today(utcNow, BuenosAires);

        Assert.Equal(new DateOnly(2026, 12, 15), today);
    }

    [Fact]
    public void EarliestStartForToday_OnWholeMinute_DoesNotRoundUp()
    {
        // 13:05 UTC is 10:05 in Buenos Aires.
        var utcNow = new DateTime(2026, 12, 16, 13, 5, 0, DateTimeKind.Utc);

        var earliest = BusinessTime.EarliestStartForToday(utcNow, BuenosAires);

        Assert.Equal(new TimeOnly(10, 5), earliest);
    }

    [Fact]
    public void EarliestStartForToday_WithSeconds_RoundsUpToNextMinute()
    {
        var utcNow = new DateTime(2026, 12, 16, 13, 5, 1, DateTimeKind.Utc);

        var earliest = BusinessTime.EarliestStartForToday(utcNow, BuenosAires);

        Assert.Equal(new TimeOnly(10, 6), earliest);
    }

    [Fact]
    public void EarliestStartForToday_AtEndOfDay_ReturnsNull()
    {
        // 02:59:10 UTC of the next day is 23:59:10 in Buenos Aires; rounding up reaches midnight.
        var utcNow = new DateTime(2026, 12, 17, 2, 59, 10, DateTimeKind.Utc);

        var earliest = BusinessTime.EarliestStartForToday(utcNow, BuenosAires);

        Assert.Null(earliest);
    }

    [Fact]
    public void ToUtc_ConvertsBusinessLocalTimeToUtc()
    {
        var utc = BusinessTime.ToUtc(
            new DateOnly(2026, 12, 20),
            new TimeOnly(9, 0),
            BuenosAires);

        Assert.Equal(new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc), utc);
    }
}
