using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.Auth.DTOs;

public sealed class RegisterRequest : IValidatableObject
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Email format is invalid.")]
    [StringLength(254, ErrorMessage = "Email must not exceed 254 characters.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Phone is required.")]
    [StringLength(30, MinimumLength = 6, ErrorMessage = "Phone must be between 6 and 30 characters.")]
    public string Phone { get; init; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    public string Password { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Name) && Name.Trim().Length < 2)
        {
            yield return new ValidationResult("Name must be between 2 and 100 characters.", [nameof(Name)]);
        }

        if (!string.IsNullOrEmpty(Phone) && Phone.Trim().Length < 6)
        {
            yield return new ValidationResult("Phone must be between 6 and 30 characters.", [nameof(Phone)]);
        }
    }
}

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Email format is invalid.")]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; init; } = string.Empty;
}

public sealed record AuthUserDto(string Id, string Name, string Email, string? Phone, string Role);

public sealed record AuthResponse(string Token, AuthUserDto User);

public sealed record CurrentUserResponse(string Id, string Name, string Email, string? Phone, string Role, bool IsActive);
