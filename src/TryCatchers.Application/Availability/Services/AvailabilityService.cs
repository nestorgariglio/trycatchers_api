using System.Globalization;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Application.Availability.Services;

public sealed class AvailabilityService(
    IAvailabilityRepository repository,
    TimeProvider timeProvider) : IAvailabilityService
{
    public async Task<AvailabilityResponse> GetAsync(
        string professionalId,
        string serviceId,
        string date,
        CancellationToken cancellationToken = default)
    {
        var normalizedProfessionalId = (professionalId ?? string.Empty).Trim();
        var normalizedServiceId = (serviceId ?? string.Empty).Trim();

        if (normalizedProfessionalId.Length == 0 ||
            normalizedServiceId.Length == 0 ||
            string.IsNullOrWhiteSpace(date))
        {
            throw new BadRequestException(
                "VALIDATION_ERROR",
                "professionalId, serviceId and date are required.");
        }

        if (!DateOnly.TryParseExact(
                date.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDate))
        {
            throw new BadRequestException(
                "VALIDATION_ERROR",
                "date must use the YYYY-MM-DD format.");
        }

        var settings = await repository.GetBusinessSettingsAsync(cancellationToken);

        if (settings is null)
        {
            throw new NotFoundException(
                "BUSINESS_SETTINGS_NOT_FOUND",
                "Business settings not found.");
        }

        var professional = await repository.GetProfessionalAsync(
            normalizedProfessionalId,
            cancellationToken);

        if (professional is null || !professional.IsActive)
        {
            throw new NotFoundException("PROFESSIONAL_NOT_FOUND", "Professional not found.");
        }

        var service = await repository.GetServiceAsync(normalizedServiceId, cancellationToken);

        if (service is null || !service.IsActive)
        {
            throw new NotFoundException("SERVICE_NOT_FOUND", "Service not found.");
        }

        var normalizedDate = parsedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Timezone);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var today = BusinessTime.Today(utcNow, timeZone);

        if (parsedDate < today)
        {
            return CreateResponse(normalizedDate, normalizedProfessionalId, normalizedServiceId, service, []);
        }

        TimeOnly? earliestStart = null;

        if (parsedDate == today)
        {
            earliestStart = BusinessTime.EarliestStartForToday(utcNow, timeZone);

            if (earliestStart is null)
            {
                return CreateResponse(normalizedDate, normalizedProfessionalId, normalizedServiceId, service, []);
            }
        }

        var day = settings.Schedule.FirstOrDefault(
            scheduleDay => scheduleDay.DayOfWeek == (int)parsedDate.DayOfWeek);

        if (day is null || !day.IsOpen || day.Shifts.Count == 0)
        {
            return CreateResponse(normalizedDate, normalizedProfessionalId, normalizedServiceId, service, []);
        }

        var busyIntervals = await repository.GetBusyIntervalsAsync(
            normalizedProfessionalId,
            parsedDate,
            cancellationToken);

        var slots = AvailabilitySlotGenerator.Generate(
            day.Shifts,
            busyIntervals,
            service.DurationMinutes,
            earliestStart);

        var formattedSlots = slots
            .Select(slot => slot.ToString("HH:mm", CultureInfo.InvariantCulture))
            .ToList();

        return CreateResponse(
            normalizedDate,
            normalizedProfessionalId,
            normalizedServiceId,
            service,
            formattedSlots);
    }

    private static AvailabilityResponse CreateResponse(
        string date,
        string professionalId,
        string serviceId,
        ServiceAvailability service,
        IReadOnlyList<string> availableSlots) =>
        new(
            date,
            professionalId,
            serviceId,
            service.DurationMinutes,
            availableSlots);
}
