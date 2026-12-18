using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.Services.DTOs;

public sealed class UpdateServiceStatusRequest
{
    [Required(ErrorMessage = "IsActive is required.")]
    public bool? IsActive { get; init; }
}
