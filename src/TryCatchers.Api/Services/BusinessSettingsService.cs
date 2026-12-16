using TryCatchers.Api.Domain;
using TryCatchers.Api.DTOs;
using TryCatchers.Api.Repositories;
using TryCatchers.Api.Validators;

namespace TryCatchers.Api.Services;

public class BusinessSettingsService : IBusinessSettingsService
{
    private readonly IBusinessSettingsRepository _repository;

    public BusinessSettingsService(IBusinessSettingsRepository repository)
    {
        _repository = repository;
    }

    public async Task<BusinessSettingsResponse?> GetAsync()
    {
        var settings = await _repository.GetBusinessSettingsAsync();

        if (settings is null)
        {
            return null;
        }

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

    public async Task<List<string>> UpdateAsync(UpdateBusinessSettingsRequest request)
    {
        var errors = BusinessSettingsValidator.Validate(request);

        if (errors.Count > 0)
        {
            return errors;
        }

        var settings = await _repository.GetBusinessSettingsAsync();

        if (settings is null)
        {
            errors.Add("No se encontró la configuración del negocio.");
            return errors;
        }

        settings.BusinessName = request.BusinessName;
        settings.Timezone = request.Timezone;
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

        await _repository.UpdateBusinessSettingsAsync(settings);

        return errors;
    }
}
