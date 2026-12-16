using TryCatchers.Application.Services.DTOs;

namespace TryCatchers.Application.Services.Interfaces;

public interface IServiceService
{
    Task<IReadOnlyList<ServiceResponse>> ListAsync(
        string? search,
        string? categoryId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> CreateAsync(
        CreateServiceRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> UpdateAsync(
        string id,
        UpdateServiceRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> UpdateStatusAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default);
}
