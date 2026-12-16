using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.Services.DTOs;

public abstract class ServiceInputRequest : IValidatableObject
{
    [Required(ErrorMessage = "CategoryId is required.")]
    public string CategoryId { get; init; } = string.Empty;

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters.")]
    public string Description { get; init; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "DurationMinutes must be greater than zero.")]
    public int DurationMinutes { get; init; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Price must be zero or greater.")]
    public decimal Price { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(CategoryId) && CategoryId.Trim().Length == 0)
        {
            yield return new ValidationResult("CategoryId is required.", [nameof(CategoryId)]);
        }

        if (!string.IsNullOrEmpty(Name) && Name.Trim().Length < 2)
        {
            yield return new ValidationResult("Name must be between 2 and 100 characters.", [nameof(Name)]);
        }
    }
}

public sealed class CreateServiceRequest : ServiceInputRequest;

public sealed class UpdateServiceRequest : ServiceInputRequest;

public sealed class UpdateServiceStatusRequest
{
    [Required(ErrorMessage = "IsActive is required.")]
    public bool? IsActive { get; init; }
}

public sealed record ServiceResponse(
    string Id,
    string CategoryId,
    string CategoryName,
    string Name,
    string Description,
    int DurationMinutes,
    decimal Price,
    bool IsActive);

public sealed record ServiceStatusResponse(string Id, bool IsActive);
