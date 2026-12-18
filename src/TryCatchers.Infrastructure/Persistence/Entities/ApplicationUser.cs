using Microsoft.AspNetCore.Identity;

namespace TryCatchers.Infrastructure.Persistence.Entities;

public sealed class ApplicationUser : IdentityUser
{
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
