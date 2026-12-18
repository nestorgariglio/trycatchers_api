using TryCatchers.Application.Exceptions;
using TryCatchers.Application.ServiceCategories.DTOs;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Domain.ServiceCategories;

namespace TryCatchers.Application.ServiceCategories.Services;

public sealed class ServiceCategoryService(
    IServiceCategoryRepository repository) : IServiceCategoryService
{
    public async Task<IReadOnlyList<ServiceCategoryResponse>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var categories = await repository.ListAsync(cancellationToken);

        return categories
            .Select(category => new ServiceCategoryResponse(
                category.Id,
                category.Name))
            .ToList();
    }

    public async Task<ServiceCategoryResponse> CreateAsync(
        CreateServiceCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var category = new ServiceCategory
        {
            Name = request.Name.Trim()
        };

        var created = await repository.CreateAsync(category, cancellationToken);

        return new ServiceCategoryResponse(created.Id, created.Name);
    }

    public async Task<ServiceCategoryResponse> UpdateAsync(
        string id,
        UpdateServiceCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var updated = await repository.UpdateAsync(
            id,
            request.Name.Trim(),
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException("CATEGORY_NOT_FOUND", "Category not found.");
        }

        return new ServiceCategoryResponse(updated.Id, updated.Name);
    }

    public async Task DeleteAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var category = await repository.GetByIdAsync(id, cancellationToken);

        if (category is null)
        {
            throw new NotFoundException("CATEGORY_NOT_FOUND", "Category not found.");
        }

        if (await repository.HasServicesAsync(id, cancellationToken))
        {
            throw new ConflictException(
                "CATEGORY_HAS_SERVICES",
                "Cannot delete a category that has associated services.");
        }

        await repository.DeleteAsync(id, cancellationToken);
    }
}