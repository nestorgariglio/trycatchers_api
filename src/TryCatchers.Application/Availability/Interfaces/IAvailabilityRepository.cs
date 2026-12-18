using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Application.Availability.Interfaces;

public interface IAvailabilityRepository
{
    Task<ProfessionalAvailability?> GetProfessionalAsync(
        string professionalId, CancellationToken cancellationToken = default);

    Task<ServiceAvailability?> GetServiceAsync(
        string serviceId, CancellationToken cancellationToken = default);

    Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId, DateOnly date, CancellationToken cancellationToken = default);
}
