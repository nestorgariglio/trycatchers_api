using Microsoft.EntityFrameworkCore;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Professionals;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IProfessionalRepository"/>.
/// </summary>
public sealed class EfProfessionalRepository(ApplicationDbContext dbContext) : IProfessionalRepository
{
    public async Task<IReadOnlyList<Professional>> ListAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Professionals
            .AsNoTracking()
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => MapToDomain(p))
            .ToListAsync(cancellationToken);
    }

    public async Task<Professional> CreateAsync(
        Professional professional,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(professional);

        var entity = new ProfessionalRecord
        {
            Id = string.IsNullOrWhiteSpace(professional.Id) ? IdGenerator.NewId() : professional.Id,
            Name = professional.Name,
            Specialty = professional.Specialty,
            Phone = professional.Phone,
            IsActive = professional.IsActive
        };

        dbContext.Professionals.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToDomain(entity);
    }

    public async Task<Professional?> UpdateAsync(
        string id,
        string name,
        string specialty,
        string phone,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Professionals
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        entity.Name = name;
        entity.Specialty = specialty;
        entity.Phone = phone;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToDomain(entity);
    }

    public async Task<Professional?> UpdateStatusAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Professionals
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        entity.IsActive = isActive;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToDomain(entity);
    }

    private static Professional MapToDomain(ProfessionalRecord entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Specialty = entity.Specialty,
        Phone = entity.Phone,
        IsActive = entity.IsActive
    };
}
