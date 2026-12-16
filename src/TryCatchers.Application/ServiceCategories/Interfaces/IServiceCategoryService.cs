using TryCatchers.Application.ServiceCategories.DTOs;

namespace TryCatchers.Application.ServiceCategories.Interfaces;

public interface IServiceCategoryService
{
    Task<IReadOnlyList<ServiceCategoryResponse>> ListAsync(
        CancellationToken cancellationToken = default);

    Task<ServiceCategoryResponse> CreateAsync(
        CreateServiceCategoryRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceCategoryResponse> UpdateAsync(
        string id,
        UpdateServiceCategoryRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string id,
        CancellationToken cancellationToken = default);
}
