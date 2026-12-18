using BusinessSettingsEntity = TryCatchers.Domain.Settings.BusinessSettings;
using TryCatchers.Application.BusinessSettings.DTOs;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Settings;
using TryCatchers.Application.BusinessSettings.Validators;

namespace TryCatchers.Application.BusinessSettings.Services;

public sealed class BusinessSettingsService(
    IBusinessSettingsRepository repository) : IBusinessSettingsService
{
    public async Task<BusinessSettingsResponse?> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = await repository.GetBusinessSettingsAsync(cancellationToken);

        if (settings is null)
            return null;

        return MapToResponse(settings);
    }

    public async Task<BusinessSettingsResponse> UpdateAsync(
        UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = BusinessSettingsValidator.Validate(request);

        if (errors.Count > 0)
            throw new BadRequestException(
                "VALIDATION_ERROR",
                "La configuración contiene errores.",
                errors);

        var settings = await repository.GetBusinessSettingsAsync(cancellationToken);

        if (settings is null)
            throw new NotFoundException(
                "BUSINESS_SETTINGS_NOT_FOUND",
                "No se encontró la configuración del negocio.");

        settings.BusinessName = request.BusinessName.Trim();
        settings.Timezone = request.Timezone.Trim();
        settings.MinCancellationHours = request.MinCancellationHours;

        settings.Schedule = request.Schedule.Select(day => new BusinessDaySchedule
        {
            DayOfWeek = day.DayOfWeek,
            IsOpen = day.IsOpen,
            Shifts = day.Shifts.Select(shift => new BusinessShift
            {
                OpenTime = shift.OpenTime,
                CloseTime = shift.CloseTime
            }).ToList()
        }).ToList();

        await repository.UpdateBusinessSettingsAsync(settings, cancellationToken);

        return MapToResponse(settings);
    }

    private static BusinessSettingsResponse MapToResponse(
        BusinessSettingsEntity settings)
    {
        return new BusinessSettingsResponse
        {
            BusinessName = settings.BusinessName,
            Timezone = settings.Timezone,
            MinCancellationHours = settings.MinCancellationHours,
            Schedule = settings.Schedule.Select(day => new BusinessDayScheduleResponse
            {
                DayOfWeek = day.DayOfWeek,
                IsOpen = day.IsOpen,
                Shifts = day.Shifts.Select(shift => new BusinessShiftResponse
                {
                    OpenTime = shift.OpenTime,
                    CloseTime = shift.CloseTime
                }).ToList()
            }).ToList()
        };
    }
}
