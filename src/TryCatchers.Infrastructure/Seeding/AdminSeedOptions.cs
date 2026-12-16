using Microsoft.Extensions.Configuration;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Credentials for the initial <c>Admin</c> created on startup when no Admin exists.
/// Keys are the ones agreed in <c>docs/ACUERDOS_Y_CONTRATOS.md</c> (2.3).
/// </summary>
public sealed class AdminSeedOptions
{
    public const string EmailKey = "SEED_ADMIN_EMAIL";
    public const string PasswordKey = "SEED_ADMIN_PASSWORD";
    public const string NameKey = "SEED_ADMIN_NAME";

    public string Email { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Email) &&
        !string.IsNullOrWhiteSpace(Password) &&
        !string.IsNullOrWhiteSpace(Name);

    public static AdminSeedOptions FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new AdminSeedOptions
        {
            Email = configuration[EmailKey]?.Trim() ?? string.Empty,
            Password = configuration[PasswordKey] ?? string.Empty,
            Name = configuration[NameKey]?.Trim() ?? string.Empty
        };
    }
}
