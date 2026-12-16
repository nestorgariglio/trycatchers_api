using TryCatchers.Application.Professionals.DTOs;

namespace TryCatchers.Application.Professionals.Interfaces;

public interface IProfessionalService
{
    Task<IReadOnlyList<ProfessionalResponse>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default);
    Task<ProfessionalResponse> CreateAsync(CreateProfessionalRequest request, CancellationToken cancellationToken = default);
    Task<ProfessionalResponse> UpdateAsync(string id, UpdateProfessionalRequest request, CancellationToken cancellationToken = default);
    Task<ProfessionalStatusResponse> UpdateStatusAsync(string id, UpdateProfessionalStatusRequest request, CancellationToken cancellationToken = default);
}
