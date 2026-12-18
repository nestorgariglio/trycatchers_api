using MongoDB.Bson;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Domain.Services;

namespace TryCatchers.Api.Tests.Services;

public class InMemoryServiceRepository : IServiceRepository
{
    private readonly List<Service> _services = [];

    public Task<IReadOnlyList<Service>> ListAsync(
        string? search,
        string? categoryId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Service> query = _services;

        if (!includeInactive)
            query = query.Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(s =>
                s.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
            query = query.Where(s => s.CategoryId == categoryId);

        return Task.FromResult<IReadOnlyList<Service>>(
            query.OrderBy(s => s.Name).ToList());
    }

    public Task<Service> CreateAsync(
        Service service,
        CancellationToken cancellationToken = default)
    {
        service.Id = ObjectId.GenerateNewId().ToString();
        _services.Add(service);

        return Task.FromResult(service);
    }

    public Task<Service?> UpdateAsync(
        string id,
        string categoryId,
        string name,
        string description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default)
    {
        var service = _services.FirstOrDefault(s => s.Id == id);

        if (service is null)
            return Task.FromResult<Service?>(null);

        service.CategoryId = categoryId;
        service.Name = name;
        service.Description = description;
        service.DurationMinutes = durationMinutes;
        service.Price = price;

        return Task.FromResult<Service?>(service);
    }

    public Task<Service?> UpdateStatusAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var service = _services.FirstOrDefault(s => s.Id == id);

        if (service is null)
            return Task.FromResult<Service?>(null);

        service.IsActive = isActive;

        return Task.FromResult<Service?>(service);
    }

    public Task SeedAsync(Service service)
    {
        _services.Add(service);
        return Task.CompletedTask;
    }
}
