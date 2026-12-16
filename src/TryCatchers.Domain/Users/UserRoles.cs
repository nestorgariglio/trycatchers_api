namespace TryCatchers.Domain.Users;

/// <summary>
/// Role names as persisted in <c>users.role</c> and emitted in the JWT. Keep the spelling
/// aligned with the ERS enum (<c>Admin</c> | <c>Operator</c> | <c>Client</c>).
/// </summary>
public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Operator = "Operator";
    public const string Client = "Client";
}
