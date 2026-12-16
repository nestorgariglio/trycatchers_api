namespace TryCatchers.Application.Auth;

/// <summary>
/// Named authorization policies shared across API endpoints.
/// </summary>
public static class AuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string StaffOnly = "StaffOnly";
    public const string ClientOnly = "ClientOnly";
}
