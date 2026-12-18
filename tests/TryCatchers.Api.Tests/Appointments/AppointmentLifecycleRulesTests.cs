using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Appointments;

public class AppointmentLifecycleRulesTests
{
    private static readonly TimeZoneInfo BuenosAires =
        TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    private static readonly DateTime UtcNow = new(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(AppointmentStatus.Pending, true)]
    [InlineData(AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    public void CanComplete_OnlyAllowsPending(AppointmentStatus status, bool expected)
    {
        Assert.Equal(expected, AppointmentLifecycleRules.CanComplete(status));
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending, true)]
    [InlineData(AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    public void CanCancel_OnlyAllowsPending(AppointmentStatus status, bool expected)
    {
        Assert.Equal(expected, AppointmentLifecycleRules.CanCancel(status));
    }

    [Fact]
    public void CanCancelByClient_AllowsPendingWithinWindowAndBeforeStart()
    {
        // 2026-12-18 09:00 in Buenos Aires is 2026-12-18 12:00 UTC: 47 hours after UtcNow.
        var allowed = AppointmentLifecycleRules.CanCancelByClient(
            AppointmentStatus.Pending,
            new DateOnly(2026, 12, 18),
            new TimeOnly(9, 0),
            UtcNow,
            minCancellationHours: 24,
            BuenosAires);

        Assert.True(allowed);
    }

    [Fact]
    public void CanCancelByClient_AllowsExactNoticeBoundary()
    {
        // UtcNow is 10:00 local; start 12:00 local on 2026-12-16 is exactly 2 hours away.
        var exactlyTwoHours = AppointmentLifecycleRules.CanCancelByClient(
            AppointmentStatus.Pending,
            new DateOnly(2026, 12, 16),
            new TimeOnly(12, 0),
            UtcNow,
            minCancellationHours: 2,
            BuenosAires);

        Assert.True(exactlyTwoHours);
    }

    [Fact]
    public void CanCancelByClient_RejectsInsideNoticeWindow()
    {
        // 2026-12-18 09:00 local is 47 hours away; 48 required.
        var rejected = AppointmentLifecycleRules.CanCancelByClient(
            AppointmentStatus.Pending,
            new DateOnly(2026, 12, 18),
            new TimeOnly(9, 0),
            UtcNow,
            minCancellationHours: 48,
            BuenosAires);

        Assert.False(rejected);
    }

    [Fact]
    public void CanCancelByClient_RejectsAlreadyStartedAppointment()
    {
        // 2026-12-16 09:00 local = 12:00 UTC, one hour before UtcNow.
        var rejected = AppointmentLifecycleRules.CanCancelByClient(
            AppointmentStatus.Pending,
            new DateOnly(2026, 12, 16),
            new TimeOnly(9, 0),
            UtcNow,
            minCancellationHours: 0,
            BuenosAires);

        Assert.False(rejected);
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    public void CanCancelByClient_RejectsNonPendingStatus(AppointmentStatus status)
    {
        var rejected = AppointmentLifecycleRules.CanCancelByClient(
            status,
            new DateOnly(2026, 12, 18),
            new TimeOnly(9, 0),
            UtcNow,
            minCancellationHours: 0,
            BuenosAires);

        Assert.False(rejected);
    }
}
