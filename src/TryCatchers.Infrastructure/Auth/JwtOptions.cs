using System.ComponentModel.DataAnnotations;
using System.Text;

namespace TryCatchers.Infrastructure.Auth;

/// <summary>
/// JWT signing and validation settings bound from environment configuration.
/// </summary>
public sealed class JwtOptions
{
    public const string SecretKey = "JWT_SECRET";
    public const string ExpirationMinutesKey = "JWT_EXPIRATION_MINUTES";
    public const string IssuerKey = "JWT_ISSUER";
    public const string AudienceKey = "JWT_AUDIENCE";
    public const string DefaultIssuer = "TryCatchers.Api";
    public const string DefaultAudience = "TryCatchers.Client";
    public const int DefaultExpirationMinutes = 480;

    [Required(ErrorMessage = "Missing required configuration: JWT_SECRET.")]
    [MinLength(32, ErrorMessage = "Invalid configuration: JWT_SECRET must be at least 32 characters.")]
    public string Secret { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Invalid configuration: JWT_EXPIRATION_MINUTES must be a positive integer.")]
    public int ExpirationMinutes { get; set; } = DefaultExpirationMinutes;

    public string Issuer { get; set; } = DefaultIssuer;

    public string Audience { get; set; } = DefaultAudience;

    public bool HasMinimumKeyEntropy() => Encoding.UTF8.GetByteCount(Secret) >= 32;
}
