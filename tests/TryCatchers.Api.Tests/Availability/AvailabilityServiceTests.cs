using System.Globalization;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Services;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Availability;

public class AvailabilityServiceTests
{
    private const string Timezone = "America/Argentina/Buenos_Aires";

    private static TimeRange Range(string start, string end) =>
        new(
            TimeOnly.ParseExact(start, "HH:mm", CultureInfo.InvariantCulture),
            TimeOnly.ParseExact(end, "HH:mm", CultureInfo.InvariantCulture));

    private static BusinessScheduleDay OpenDay(DayOfWeek day, params TimeRange[] shifts) =>
        new((int)day, true, shifts);

    private static BusinessScheduleDay ClosedDay(DayOfWeek day) =>
        new((int)day, false, []);

    private static AvailabilityService CreateService(
        InMemoryAvailabilityRepository repository,
        DateTime utcNow) =>
        new(repository, new FixedTimeProvider(utcNow));

    private static InMemoryAvailabilityRepository CreateRepository(
        DayOfWeek openDay,
        params TimeRange[] shifts)
    {
        var schedule = new List<BusinessScheduleDay>();

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            schedule.Add(day == openDay ? OpenDay(day, shifts) : ClosedDay(day));
        }

        return new InMemoryAvailabilityRepository
        {
            Professional = new ProfessionalAvailability("507f1f77bcf86cd799439011", true),
            Service = new ServiceAvailability("507f1f77bcf86cd799439012", 30, true),
            BusinessSettings = new BusinessScheduleInfo(Timezone, schedule)
        };
    }

    [Theory]
    [InlineData("", "svc", "2026-12-18")]
    [InlineData("pro", "", "2026-12-18")]
    [InlineData("pro", "svc", "")]
    [InlineData("pro", "svc", "18/12/2026")]
    [InlineData("pro", "svc", "2026-12-32")]
    public async Task GetAsync_WithInvalidQuery_ThrowsValidationError(
        string professionalId,
        string serviceId,
        string date)
    {
        var repository = CreateRepository(
            DayOfWeek.Friday,
            Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.GetAsync(professionalId, serviceId, date));

        Assert.Equal("VALIDATION_ERROR", exception.Code);
    }

    [Fact]
    public async Task GetAsync_WhenBusinessSettingsMissing_ThrowsNotFound()
    {
        var repository = CreateRepository(DayOfWeek.Friday, Range("09:00", "18:00"));
        repository.BusinessSettings = null;
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetAsync("pro", "svc", "2026-12-18"));

        Assert.Equal("BUSINESS_SETTINGS_NOT_FOUND", exception.Code);
    }

    [Fact]
    public async Task GetAsync_WhenProfessionalMissingOrInactive_ThrowsProfessionalNotFound()
    {
        var repository = CreateRepository(DayOfWeek.Friday, Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        repository.Professional = null;
        var missing = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetAsync("pro", "svc", "2026-12-18"));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", missing.Code);

        repository.Professional = new ProfessionalAvailability("pro", false);
        var inactive = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetAsync("pro", "svc", "2026-12-18"));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", inactive.Code);
    }

    [Fact]
    public async Task GetAsync_WhenServiceMissingOrInactive_ThrowsServiceNotFound()
    {
        var repository = CreateRepository(DayOfWeek.Friday, Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        repository.Service = null;
        var missing = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetAsync("pro", "svc", "2026-12-18"));
        Assert.Equal("SERVICE_NOT_FOUND", missing.Code);

        repository.Service = new ServiceAvailability("svc", 30, false);
        var inactive = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetAsync("pro", "svc", "2026-12-18"));
        Assert.Equal("SERVICE_NOT_FOUND", inactive.Code);
    }

    [Fact]
    public async Task GetAsync_WhenDayIsClosed_ReturnsEmptySlots_WithoutQueryingBusyIntervals()
    {
        // 2026-12-16 is Wednesday; only Friday is open.
        var repository = CreateRepository(DayOfWeek.Friday, Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        var response = await service.GetAsync("pro", "svc", "2026-12-16");

        Assert.Empty(response.AvailableSlots);
        Assert.Equal(30, response.DurationMinutes);
        Assert.Equal(0, repository.BusyQueryCount);
    }

    [Fact]
    public async Task GetAsync_WhenDateIsInThePast_ReturnsEmptySlots_WithoutQueryingBusyIntervals()
    {
        // 2026-12-16 13:00 UTC is 10:00 in Buenos Aires.
        var repository = CreateRepository(DayOfWeek.Wednesday, Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        var response = await service.GetAsync("pro", "svc", "2026-12-15");

        Assert.Empty(response.AvailableSlots);
        Assert.Equal("2026-12-15", response.Date);
        Assert.Equal(0, repository.BusyQueryCount);
    }

    [Fact]
    public async Task GetAsync_WhenToday_UsesBusinessTimezone_AndExcludesTimesAlreadyStarted()
    {
        // 13:05:30 UTC is 10:05:30 in Buenos Aires, so the earliest allowed start is 10:06.
        var repository = CreateRepository(DayOfWeek.Wednesday, Range("09:00", "11:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 5, 30, DateTimeKind.Utc));

        var response = await service.GetAsync("pro", "svc", "2026-12-16");

        Assert.Equal(1, repository.BusyQueryCount);
        Assert.Equal("10:10", response.AvailableSlots[0]);
        Assert.Equal("10:30", response.AvailableSlots[^1]);
        Assert.DoesNotContain("10:05", response.AvailableSlots);
    }

    [Fact]
    public async Task GetAsync_TreatsTodayUsingBusinessTimezone_AcrossUtcDayBoundary()
    {
        // 2026-12-17 01:00 UTC is 2026-12-16 22:00 in Buenos Aires: the request for 2026-12-16
        // is "today" (open day path), not a past date.
        var repository = CreateRepository(DayOfWeek.Wednesday, Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 17, 1, 0, 0, DateTimeKind.Utc));

        var response = await service.GetAsync("pro", "svc", "2026-12-16");

        Assert.Equal(1, repository.BusyQueryCount);
        Assert.Empty(response.AvailableSlots);
    }

    [Fact]
    public async Task GetAsync_WhenFutureDate_ReturnsSlotsAroundBusyIntervals()
    {
        // 2026-12-18 is a Friday.
        var repository = CreateRepository(DayOfWeek.Friday, Range("09:00", "11:00"));
        repository.Service = new ServiceAvailability("svc", 20, true);
        repository.BusyIntervals.Add(Range("10:00", "10:30"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        var response = await service.GetAsync("pro", "svc", "2026-12-18");

        Assert.Contains("09:00", response.AvailableSlots);
        Assert.DoesNotContain("10:00", response.AvailableSlots);
        Assert.Contains("10:30", response.AvailableSlots);
        Assert.Equal(20, response.DurationMinutes);
    }

    [Fact]
    public async Task GetAsync_TrimsIds_AndReturnsNormalizedContractFields()
    {
        var repository = CreateRepository(DayOfWeek.Friday, Range("09:00", "18:00"));
        var service = CreateService(repository, new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        var response = await service.GetAsync("  pro  ", "  svc  ", " 2026-12-18 ");

        Assert.Equal("2026-12-18", response.Date);
        Assert.Equal("pro", response.ProfessionalId);
        Assert.Equal("svc", response.ServiceId);
        Assert.Equal(30, response.DurationMinutes);
        Assert.Equal("09:00", response.AvailableSlots[0]);
    }
}
