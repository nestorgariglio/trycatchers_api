using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.Professionals.DTOs;

public abstract class ProfessionalInputRequest : IValidatableObject
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Specialty is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Specialty must be between 2 and 100 characters.")]
    public string Specialty { get; init; } = string.Empty;

    [Required(ErrorMessage = "Phone is required.")]
    [StringLength(30, MinimumLength = 6, ErrorMessage = "Phone must be between 6 and 30 characters.")]
    public string Phone { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Name) && Name.Trim().Length < 2)
        {
            yield return new ValidationResult("Name must be between 2 and 100 characters.", [nameof(Name)]);
        }

        if (!string.IsNullOrEmpty(Specialty) && Specialty.Trim().Length < 2)
        {
            yield return new ValidationResult("Specialty must be between 2 and 100 characters.", [nameof(Specialty)]);
        }

        if (!string.IsNullOrEmpty(Phone) && Phone.Trim().Length < 6)
        {
            yield return new ValidationResult("Phone must be between 6 and 30 characters.", [nameof(Phone)]);
        }
    }
}

public sealed class CreateProfessionalRequest : ProfessionalInputRequest;

public sealed class UpdateProfessionalRequest : ProfessionalInputRequest;

public sealed class UpdateProfessionalStatusRequest
{
    [Required(ErrorMessage = "IsActive is required.")]
    public bool? IsActive { get; init; }
}

public sealed record ProfessionalResponse(
    string Id,
    string Name,
    string Specialty,
    string Phone,
    bool IsActive);

public sealed record ProfessionalStatusResponse(string Id, bool IsActive);
