using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Professionals.DTOs;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Professionals;

namespace TryCatchers.Application.Professionals.Services;

/// <summary>
/// Orchestrates catalog listing and administrative management of professionals.
/// </summary>
public sealed class ProfessionalService(IProfessionalRepository professionalRepository) : IProfessionalService
{
    public async Task<IReadOnlyList<ProfessionalResponse>> ListAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var professionals = await professionalRepository.ListAsync(includeInactive, cancellationToken);
        return professionals.Select(MapToResponse).ToList();
    }

    public async Task<ProfessionalResponse> CreateAsync(
        CreateProfessionalRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var professional = new Professional
        {
            Name = request.Name.Trim(),
            Specialty = request.Specialty.Trim(),
            Phone = request.Phone.Trim(),
            IsActive = true
        };

        var created = await professionalRepository.CreateAsync(professional, cancellationToken);
        return MapToResponse(created);
    }

    public async Task<ProfessionalResponse> UpdateAsync(
        string id,
        UpdateProfessionalRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedId = (id ?? string.Empty).Trim();
        var updated = await professionalRepository.UpdateAsync(
            normalizedId,
            request.Name.Trim(),
            request.Specialty.Trim(),
            request.Phone.Trim(),
            cancellationToken);

        if (updated is null)
        {
            throw new NotFoundException("PROFESSIONAL_NOT_FOUND", "Professional not found.");
        }

        return MapToResponse(updated);
    }

    public async Task<ProfessionalStatusResponse> UpdateStatusAsync(
        string id,
        UpdateProfessionalStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var isActive = request.IsActive
            ?? throw new BadRequestException("VALIDATION_ERROR", "IsActive is required.");

        var normalizedId = (id ?? string.Empty).Trim();
        var updated = await professionalRepository.UpdateStatusAsync(normalizedId, isActive, cancellationToken);
        if (updated is null)
        {
            throw new NotFoundException("PROFESSIONAL_NOT_FOUND", "Professional not found.");
        }

        return new ProfessionalStatusResponse(updated.Id, updated.IsActive);
    }

    private static ProfessionalResponse MapToResponse(Professional professional) => new(
        professional.Id,
        professional.Name,
        professional.Specialty,
        professional.Phone,
        professional.IsActive);
}
