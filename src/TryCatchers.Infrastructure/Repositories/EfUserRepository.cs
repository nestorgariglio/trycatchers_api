using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// EF Core + ASP.NET Core Identity adapter for <see cref="IUserRepository"/>.
/// </summary>
public sealed class EfUserRepository(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager) : IUserRepository
{
    public async Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            return null;
        }

        var lookupEmail = userManager.NormalizeEmail(normalizedEmail.Trim());
        return await QueryUserAsync(u => u.NormalizedEmail == lookupEmail, cancellationToken);
    }

    public async Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return await QueryUserAsync(u => u.Id == id, cancellationToken);
    }

    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedEmail = user.Email.Trim().ToLowerInvariant();
        var role = string.IsNullOrWhiteSpace(user.Role) ? UserRoles.Client : user.Role.Trim();
        var createdAt = user.CreatedAt == default
            ? DateTime.UtcNow
            : DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc);

        var appUser = new ApplicationUser
        {
            Id = string.IsNullOrWhiteSpace(user.Id) ? IdGenerator.NewId() : user.Id,
            Name = user.Name.Trim(),
            Email = normalizedEmail,
            UserName = normalizedEmail,
            PhoneNumber = string.IsNullOrWhiteSpace(user.Phone) ? null : user.Phone.Trim(),
            PasswordHash = user.PasswordHash,
            IsActive = user.IsActive,
            CreatedAt = createdAt
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var createResult = await userManager.CreateAsync(appUser);
            if (!createResult.Succeeded)
            {
                if (createResult.Errors.Any(e =>
                        string.Equals(e.Code, "DuplicateEmail", StringComparison.Ordinal) ||
                        string.Equals(e.Code, "DuplicateUserName", StringComparison.Ordinal)))
                {
                    throw new ConflictException("EMAIL_ALREADY_EXISTS", "A user with this email already exists.");
                }

                var message = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create user: {message}");
            }

            await EnsureRoleExistsAsync(role);

            var roleResult = await userManager.AddToRoleAsync(appUser, role);
            if (!roleResult.Succeeded)
            {
                var message = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign role '{role}': {message}");
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            dbContext.Entry(appUser).State = EntityState.Detached;
            throw new ConflictException("EMAIL_ALREADY_EXISTS", "A user with this email already exists.");
        }

        return new User
        {
            Id = appUser.Id,
            Name = appUser.Name,
            Email = appUser.Email!,
            Phone = appUser.PhoneNumber,
            PasswordHash = appUser.PasswordHash ?? string.Empty,
            Role = role,
            IsActive = appUser.IsActive,
            CreatedAt = appUser.CreatedAt
        };
    }

    private async Task<User?> QueryUserAsync(
        System.Linq.Expressions.Expression<Func<ApplicationUser, bool>> predicate,
        CancellationToken cancellationToken)
    {
        var match = await (
            from appUser in userManager.Users.AsNoTracking().Where(predicate)
            join userRole in dbContext.UserRoles.AsNoTracking() on appUser.Id equals userRole.UserId into userRoles
            from userRole in userRoles.DefaultIfEmpty()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id into roles
            from role in roles.DefaultIfEmpty()
            orderby
                role != null && role.Name == UserRoles.Admin ? 0 :
                role != null && role.Name == UserRoles.Operator ? 1 :
                role != null && role.Name == UserRoles.Client ? 2 : 3
            select new
            {
                appUser.Id,
                appUser.Name,
                Email = appUser.Email ?? string.Empty,
                appUser.PhoneNumber,
                PasswordHash = appUser.PasswordHash ?? string.Empty,
                RoleName = role != null ? role.Name : null,
                appUser.IsActive,
                appUser.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (match is null)
        {
            return null;
        }

        return new User
        {
            Id = match.Id,
            Name = match.Name,
            Email = match.Email,
            Phone = match.PhoneNumber,
            PasswordHash = match.PasswordHash,
            Role = match.RoleName ?? UserRoles.Client,
            IsActive = match.IsActive,
            CreatedAt = match.CreatedAt
        };
    }

    private async Task EnsureRoleExistsAsync(string role)
    {
        if (await roleManager.RoleExistsAsync(role))
        {
            return;
        }

        var result = await roleManager.CreateAsync(new IdentityRole(role));
        if (!result.Succeeded && !await roleManager.RoleExistsAsync(role))
        {
            var message = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to ensure Identity role '{role}': {message}");
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        if (exception.InnerException is PostgresException pg &&
            pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return true;
        }

        return exception.InnerException?.Message.Contains(
            "UNIQUE constraint failed",
            StringComparison.OrdinalIgnoreCase) == true;
    }
}
