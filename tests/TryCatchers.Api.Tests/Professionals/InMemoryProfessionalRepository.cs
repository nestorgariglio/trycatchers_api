using System.Collections.Concurrent;
using MongoDB.Bson;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Professionals;

namespace TryCatchers.Api.Tests.Professionals;

internal sealed class InMemoryProfessionalRepository : IProfessionalRepository
{
    private readonly ConcurrentDictionary<string, Professional> _professionalsById = new();

    public Task SeedAsync(Professional professional)
    {
        var stored = Clone(professional);
        if (string.IsNullOrWhiteSpace(stored.Id))
        {
            stored.Id = ObjectId.GenerateNewId().ToString();
        }

        _professionalsById[stored.Id] = stored;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Professional>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        var items = _professionalsById.Values
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ThenBy(p => p.Id, StringComparer.Ordinal)
            .Select(Clone)
            .ToList();

        return Task.FromResult<IReadOnlyList<Professional>>(items);
    }

    public Task<Professional> CreateAsync(Professional professional, CancellationToken cancellationToken = default)
    {
        var stored = Clone(professional);
        stored.Id = ObjectId.TryParse(professional.Id, out var parsed)
            ? parsed.ToString()
            : ObjectId.GenerateNewId().ToString();
        _professionalsById[stored.Id] = stored;
        return Task.FromResult(Clone(stored));
    }

    public Task<Professional?> UpdateAsync(
        string id,
        string name,
        string specialty,
        string phone,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var parsed) || !_professionalsById.TryGetValue(parsed.ToString(), out var existing))
        {
            return Task.FromResult<Professional?>(null);
        }

        existing.Name = name;
        existing.Specialty = specialty;
        existing.Phone = phone;
        return Task.FromResult<Professional?>(Clone(existing));
    }

    public Task<Professional?> UpdateStatusAsync(string id, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var parsed) || !_professionalsById.TryGetValue(parsed.ToString(), out var existing))
        {
            return Task.FromResult<Professional?>(null);
        }

        existing.IsActive = isActive;
        return Task.FromResult<Professional?>(Clone(existing));
    }

    private static Professional Clone(Professional professional) => new()
    {
        Id = professional.Id,
        Name = professional.Name,
        Specialty = professional.Specialty,
        Phone = professional.Phone,
        IsActive = professional.IsActive
    };
}
