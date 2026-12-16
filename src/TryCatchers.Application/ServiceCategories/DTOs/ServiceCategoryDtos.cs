using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.ServiceCategories.DTOs;

public sealed class CreateServiceCategoryRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; init; } = string.Empty;
}

public sealed class UpdateServiceCategoryRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters.")]
    public string Name { get; init; } = string.Empty;
}

public sealed record ServiceCategoryResponse(
    string Id,
    string Name);
