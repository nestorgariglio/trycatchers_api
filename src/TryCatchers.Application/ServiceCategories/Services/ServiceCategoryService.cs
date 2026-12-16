using TryCatchers.Application.Exceptions;
using TryCatchers.Application.ServiceCategories.DTOs;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Domain.ServiceCategories;

namespace TryCatchers.Application.ServiceCategories.Services;

public sealed class ServiceCategoryService(
    IServiceCategoryRepository categoryRepository) : IServiceCategoryService
{
    public async Task<IReadOnlyList<ServiceCategoryResponse>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var categories = await categoryRepository.ListAsync(cancellationToken);
        return categories.Select(MapToResponse).ToList();
    }

    public async Task<ServiceCategoryResponse> CreateAsync(
        CreateServiceCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = request.Name.Trim();

        var category = new ServiceCategory
        {
            Name = name
        };

        var created = await categoryRepository.CreateAsync(category, cancellationToken);
        return MapToResponse(created);
    }

    public async Task<ServiceCategoryResponse> UpdateAsync(
        string id,
        UpdateServiceCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedId = (id ?? string.Empty).Trim();
        var updated = await categoryRepository.UpdateAsync(
            normalizedId,
            request.Name.Trim(),
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException("CATEGORY_NOT_FOUND", "Category not found.");
        }

        return MapToResponse(updated);
    }

    public async Task DeleteAsync(
     string id,
     CancellationToken cancellationToken = default)
    {
        var normalizedId = (id ?? string.Empty).Trim();

        var category = await categoryRepository.GetByIdAsync(
            normalizedId,
            cancellationToken);

        if (category is null)
        {
            throw new NotFoundException("CATEGORY_NOT_FOUND", "Category not found.");
        }

        if (await categoryRepository.HasServicesAsync(normalizedId, cancellationToken))
        {
            throw new ConflictException(
                "CATEGORY_HAS_SERVICES",
                "Cannot delete a category that has associated services.");
        }

        await categoryRepository.DeleteAsync(normalizedId, cancellationToken);
    }

    private static ServiceCategoryResponse MapToResponse(ServiceCategory category) => new(
        category.Id,
        category.Name);
}


