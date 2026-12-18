using TryCatchers.Domain.ServiceCategories;

namespace TryCatchers.Application.ServiceCategories.Interfaces;

public interface IServiceCategoryRepository
{
    Task<IReadOnlyList<ServiceCategory>> ListAsync(
        CancellationToken cancellationToken = default);

    Task<ServiceCategory?> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<ServiceCategory> CreateAsync(
        ServiceCategory category,
        CancellationToken cancellationToken = default);

    Task<ServiceCategory?> UpdateAsync(
        string id,
        string name,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<bool> HasServicesAsync(
        string categoryId,
        CancellationToken cancellationToken = default);
}