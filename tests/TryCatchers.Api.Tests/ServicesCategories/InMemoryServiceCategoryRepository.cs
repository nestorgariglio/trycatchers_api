using MongoDB.Bson;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Domain.ServiceCategories;
using TryCatchers.Api.Tests.Services;

namespace TryCatchers.Api.Tests.ServiceCategories;

public class InMemoryServiceCategoryRepository : IServiceCategoryRepository
{
    private readonly List<ServiceCategory> _categories = [];
    private readonly InMemoryServiceRepository? _serviceRepository;

    public InMemoryServiceCategoryRepository(
        InMemoryServiceRepository? serviceRepository = null)
    {
        _serviceRepository = serviceRepository;
    }

    public Task<IReadOnlyList<ServiceCategory>> ListAsync(
    CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ServiceCategory>>(
            _categories.OrderBy(c => c.Name).ToList());
    }

    public Task<ServiceCategory?> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            _categories.FirstOrDefault(c => c.Id == id));
    }

    public Task<ServiceCategory> CreateAsync(
        ServiceCategory category,
        CancellationToken cancellationToken = default)
    {
        category.Id = ObjectId.GenerateNewId().ToString();
        _categories.Add(category);

        return Task.FromResult(category);
    }

    public Task<ServiceCategory?> UpdateAsync(
        string id,
        string name,
        CancellationToken cancellationToken = default)
    {
        var category = _categories.FirstOrDefault(c => c.Id == id);

        if (category is null)
            return Task.FromResult<ServiceCategory?>(null);

        category.Name = name;

        return Task.FromResult<ServiceCategory?>(category);
    }

    public Task<bool> DeleteAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var category = _categories.FirstOrDefault(c => c.Id == id);

        if (category is null)
            return Task.FromResult(false);

        _categories.Remove(category);
        return Task.FromResult(true);
    }

    public async Task<bool> HasServicesAsync(
     string categoryId,
     CancellationToken cancellationToken = default)
    {
        if (_serviceRepository is null)
            return false;

        var services = await _serviceRepository.ListAsync(
            null,
            categoryId,
            true,
            cancellationToken);

        return services.Any();
    }

    public Task SeedAsync(ServiceCategory category)
    {
        _categories.Add(category);
        return Task.CompletedTask;
    }
}
