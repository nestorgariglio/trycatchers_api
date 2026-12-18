using Microsoft.EntityFrameworkCore;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// EF Core projected read adapter for availability queries.
/// </summary>
public sealed class EfAvailabilityRepository(ApplicationDbContext dbContext) : IAvailabilityRepository
{
    private static readonly AppointmentStatus[] BusyStatuses =
    [
        AppointmentStatus.Pending,
        AppointmentStatus.Completed
    ];

    public Task<ProfessionalAvailability?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(professionalId))
        {
            return Task.FromResult<ProfessionalAvailability?>(null);
        }

        return dbContext.Professionals
            .AsNoTracking()
            .Where(p => p.Id == professionalId)
            .Select(p => new ProfessionalAvailability(p.Id, p.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<ServiceAvailability?> GetServiceAsync(
        string serviceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serviceId))
        {
            return Task.FromResult<ServiceAvailability?>(null);
        }

        return dbContext.Services
            .AsNoTracking()
            .Where(s => s.Id == serviceId)
            .Select(s => new ServiceAvailability(s.Id, s.DurationMinutes, s.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = await dbContext.BusinessSettings
            .AsNoTracking()
            .OrderBy(b => b.Id)
            .Select(b => new
            {
                b.Timezone,
                b.MinCancellationHours,
                Schedule = b.Schedule
                    .OrderBy(d => d.DayOfWeek)
                    .Select(d => new
                    {
                        d.DayOfWeek,
                        d.IsOpen,
                        Shifts = d.Shifts
                            .Select(s => new { s.OpenTime, s.CloseTime })
                            .ToList()
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (settings is null)
        {
            return null;
        }

        var schedule = settings.Schedule
            .Select(day => new BusinessScheduleDay(
                day.DayOfWeek,
                day.IsOpen,
                day.Shifts
                    .Where(s => s.CloseTime > s.OpenTime)
                    .OrderBy(s => s.OpenTime)
                    .Select(s => new TimeRange(s.OpenTime, s.CloseTime))
                    .ToList()))
            .ToList();

        return new BusinessScheduleInfo(settings.Timezone, schedule, settings.MinCancellationHours);
    }

    public async Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(professionalId))
        {
            return [];
        }

        var rows = await dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId &&
                        a.Date == date &&
                        BusyStatuses.Contains(a.Status) &&
                        a.EndTime > a.StartTime)
            .Select(a => new { a.StartTime, a.EndTime })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new TimeRange(row.StartTime, row.EndTime))
            .ToList();
    }
}
