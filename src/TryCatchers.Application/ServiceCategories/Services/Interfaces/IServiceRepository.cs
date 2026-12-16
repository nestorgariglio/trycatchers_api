using TryCatchers.Domain.Services;

namespace TryCatchers.Application.Services.Interfaces;

public interface IServiceRepository
{
    Task<IReadOnlyList<Service>> ListAsync(
        string? search,
        string? categoryId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<Service> CreateAsync(
        Service service,
        CancellationToken cancellationToken = default);

    Task<Service?> UpdateAsync(
        string id,
        string categoryId,
        string name,
        string description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default);

    Task<Service?> UpdateStatusAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default);
}
