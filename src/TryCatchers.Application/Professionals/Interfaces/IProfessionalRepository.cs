using TryCatchers.Domain.Professionals;

namespace TryCatchers.Application.Professionals.Interfaces;

public interface IProfessionalRepository
{
    Task<IReadOnlyList<Professional>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default);
    Task<Professional> CreateAsync(Professional professional, CancellationToken cancellationToken = default);
    Task<Professional?> UpdateAsync(string id, string name, string specialty, string phone, CancellationToken cancellationToken = default);
    Task<Professional?> UpdateStatusAsync(string id, bool isActive, CancellationToken cancellationToken = default);
}
