using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.Services.DTOs;

public sealed class UpdateServiceRequest
{
    [Required(ErrorMessage = "CategoryId is required.")]
    public string CategoryId { get; init; } = string.Empty;

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    public string Description { get; init; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Duration must be greater than zero.")]
    public int DurationMinutes { get; init; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal Price { get; init; }
}
