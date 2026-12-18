using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Availability;

internal sealed class InMemoryAvailabilityRepository : IAvailabilityRepository
{
    public ProfessionalAvailability? Professional { get; set; }

    public ServiceAvailability? Service { get; set; }

    public BusinessScheduleInfo? BusinessSettings { get; set; }

    public List<TimeRange> BusyIntervals { get; } = [];

    public int BusyQueryCount { get; private set; }

    public Task<ProfessionalAvailability?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Professional);

    public Task<ServiceAvailability?> GetServiceAsync(
        string serviceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Service);

    public Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(BusinessSettings);

    public Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        BusyQueryCount++;
        return Task.FromResult<IReadOnlyList<TimeRange>>(BusyIntervals.ToList());
    }
}
