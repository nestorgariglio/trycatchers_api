using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Services.DTOs;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Domain.Services;

namespace TryCatchers.Application.Services;

public sealed class ServiceService(IServiceRepository serviceRepository) : IServiceService
{
    public async Task<IReadOnlyList<ServiceResponse>> ListAsync(
        string? search,
        string? categoryId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var services = await serviceRepository.ListAsync(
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
            Price = request.Price,
            IsActive = true
        };

        var created = await serviceRepository.CreateAsync(service, cancellationToken);
        return MapToResponse(created);
    }

    public async Task<ServiceResponse> UpdateAsync(
        string id,
        UpdateServiceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updated = await serviceRepository.UpdateAsync(
            (id ?? string.Empty).Trim(),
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
        UpdateServiceStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var isActive = request.IsActive
            ?? throw new BadRequestException("VALIDATION_ERROR", "IsActive is required.");

        var updated = await serviceRepository.UpdateStatusAsync(
            (id ?? string.Empty).Trim(),
            isActive,
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException("SERVICE_NOT_FOUND", "Service not found.");
        }

        return new ServiceStatusResponse(updated.Id, updated.IsActive);
    }

    private static ServiceResponse MapToResponse(Service service) => new(
        service.Id,
        service.CategoryId,
        service.CategoryName,
        service.Name,
        service.Description,
        service.DurationMinutes,
        service.Price,
        service.IsActive);
}