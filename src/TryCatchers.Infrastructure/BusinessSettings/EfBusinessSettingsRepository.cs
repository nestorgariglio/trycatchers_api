using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Domain.Settings;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;
using BusinessSettingsEntity = TryCatchers.Domain.Settings.BusinessSettings;

namespace TryCatchers.Infrastructure.BusinessSettings;

/// <summary>
/// EF Core implementation of <see cref="IBusinessSettingsRepository"/> for the singleton
/// <c>business_settings</c> row and its weekly schedule.
/// </summary>
public sealed class EfBusinessSettingsRepository(ApplicationDbContext dbContext) : IBusinessSettingsRepository
{
    public async Task<BusinessSettingsEntity?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.BusinessSettings
            .AsNoTracking()
            .Include(settings => settings.Schedule)
            .ThenInclude(day => day.Shifts)
            .OrderBy(settings => settings.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return entity is null ? null : MapToDomain(entity);
    }

    public async Task UpdateBusinessSettingsAsync(
        BusinessSettingsEntity businessSettings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(businessSettings);

        var entity = await dbContext.BusinessSettings
            .Include(settings => settings.Schedule)
            .ThenInclude(day => day.Shifts)
            .FirstOrDefaultAsync(settings => settings.Id == businessSettings.Id, cancellationToken)
            ?? throw new InvalidOperationException("Business settings were not found.");

        entity.BusinessName = businessSettings.BusinessName;
        entity.Timezone = businessSettings.Timezone;
        entity.MinCancellationHours = businessSettings.MinCancellationHours;

        // Replace the schedule rows in two steps so the unique (settings, day) index never
        // collides between a deleted day and its replacement.
        dbContext.BusinessDaySchedules.RemoveRange(entity.Schedule);
        entity.Schedule.Clear();
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var day in businessSettings.Schedule)
        {
            entity.Schedule.Add(new BusinessDayScheduleRecord
            {
                BusinessSettingsId = entity.Id,
                DayOfWeek = day.DayOfWeek,
                IsOpen = day.IsOpen,
                Shifts = day.Shifts.Select(shift => new BusinessShiftRecord
                {
                    OpenTime = ParseTime(shift.OpenTime),
                    CloseTime = ParseTime(shift.CloseTime)
                }).ToList()
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static BusinessSettingsEntity MapToDomain(BusinessSettingsRecord entity) => new()
    {
        Id = entity.Id,
        BusinessName = entity.BusinessName,
        Timezone = entity.Timezone,
        MinCancellationHours = entity.MinCancellationHours,
        Schedule = entity.Schedule
            .OrderBy(day => day.DayOfWeek)
            .Select(day => new BusinessDaySchedule
            {
                DayOfWeek = day.DayOfWeek,
                IsOpen = day.IsOpen,
                Shifts = day.Shifts
                    .OrderBy(shift => shift.OpenTime)
                    .Select(shift => new BusinessShift
                    {
                        OpenTime = FormatTime(shift.OpenTime),
                        CloseTime = FormatTime(shift.CloseTime)
                    })
                    .ToList()
            })
            .ToList()
    };

    private static TimeOnly ParseTime(string value) =>
        TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    private static string FormatTime(TimeOnly value) =>
        value.ToString("HH:mm", CultureInfo.InvariantCulture);
}
