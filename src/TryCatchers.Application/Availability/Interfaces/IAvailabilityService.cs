using TryCatchers.Application.Availability.DTOs;

namespace TryCatchers.Application.Availability.Interfaces;

public interface IAvailabilityService
{
    Task<AvailabilityResponse> GetAsync(
        string professionalId,
        string serviceId,
        string date,
        CancellationToken cancellationToken = default);
}
