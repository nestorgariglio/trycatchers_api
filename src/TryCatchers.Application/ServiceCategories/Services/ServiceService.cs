using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Services.DTOs;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Domain.Services;

namespace TryCatchers.Application.Services.Services;

public sealed class ServiceService(
    IServiceRepository repository) : IServiceService
{
    public async Task<IReadOnlyList<ServiceResponse>> ListAsync(
        string? search,
        string? categoryId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var services = await repository.ListAsync(
            search,
            categoryId,
            includeInactive,
            cancellationToken);

        return services.Select(MapToResponse).ToList();
    }

    public async Task<ServiceResponse> CreateAsync(
        CreateServiceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var service = new Service
        {
            CategoryId = request.CategoryId.Trim(),
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            DurationMinutes = request.DurationMinutes,
            Price = request.Price
        };

        var created = await repository.CreateAsync(service, cancellationToken);

        return MapToResponse(created);
    }

    public async Task<ServiceResponse> UpdateAsync(
        string id,
        UpdateServiceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updated = await repository.UpdateAsync(
            id,
            request.CategoryId.Trim(),
            request.Name.Trim(),
            request.Description.Trim(),
            request.DurationMinutes,
            request.Price,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException("SERVICE_NOT_FOUND", "Service not found.");
        }

        return MapToResponse(updated);
    }

    public async Task<ServiceStatusResponse> UpdateStatusAsync(
     string id,
     bool isActive,
     CancellationToken cancellationToken = default)
    {
        var updated = await repository.UpdateStatusAsync(
            id,
            isActive,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException("SERVICE_NOT_FOUND", "Service not found.");
        }

        return new ServiceStatusResponse(
            updated.Id,
            updated.IsActive);
    }

    private static ServiceResponse MapToResponse(Service service)
    {
        return new ServiceResponse(
            service.Id,
            service.CategoryId,
            service.CategoryName,
            service.Name,
            service.Description,
            service.DurationMinutes,
            service.Price,
            service.IsActive);
    }
}
