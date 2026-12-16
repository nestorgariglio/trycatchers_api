using Microsoft.AspNetCore.Identity;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Domain.Users;

namespace TryCatchers.Infrastructure.Auth;

/// <summary>
/// Hashes and verifies passwords using ASP.NET Core Identity's PBKDF2 <see cref="PasswordHasher{TUser}"/>,
/// keeping hashes compatible with the initial Admin seed.
/// </summary>
public sealed class IdentityPasswordHasherService : IPasswordHasherService
{
    private static readonly PasswordHasher<User> PasswordHasher = new();

    public string HashPassword(User user, string password) =>
        PasswordHasher.HashPassword(user, password);

    public bool VerifyPassword(User user, string hashedPassword, string providedPassword) =>
        PasswordHasher.VerifyHashedPassword(user, hashedPassword, providedPassword) != PasswordVerificationResult.Failed;
}
