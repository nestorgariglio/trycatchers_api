using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Idempotent startup seed for Identity roles and the initial Admin account.
/// </summary>
internal sealed class EfAdminSeederHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<EfAdminSeederHostedService> logger) : IHostedService
{
    private static readonly string[] RequiredRoles =
    [
        UserRoles.Admin,
        UserRoles.Operator,
        UserRoles.Client
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var role in RequiredRoles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                if (!roleResult.Succeeded && !await roleManager.RoleExistsAsync(role))
                {
                    var message = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed Identity role '{role}': {message}");
                }
            }
        }

        var options = AdminSeedOptions.FromConfiguration(configuration);
        if (!options.IsConfigured)
        {
            logger.LogWarning(
                "Initial Admin seed skipped: set {EmailKey}, {PasswordKey}, and {NameKey} to create it.",
                AdminSeedOptions.EmailKey,
                AdminSeedOptions.PasswordKey,
                AdminSeedOptions.NameKey);
            return;
        }

        var existingAdmins = await userManager.GetUsersInRoleAsync(UserRoles.Admin);
        if (existingAdmins.Count > 0)
        {
            return;
        }

        var normalizedEmail = options.Email.Trim().ToLowerInvariant();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var existingUser = await userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            var currentRoles = await userManager.GetRolesAsync(existingUser);
            var nonAdminRoles = currentRoles
                .Where(role => !string.Equals(role, UserRoles.Admin, StringComparison.Ordinal))
                .ToArray();

            if (nonAdminRoles.Length > 0)
            {
                var removeRolesResult = await userManager.RemoveFromRolesAsync(existingUser, nonAdminRoles);
                if (!removeRolesResult.Succeeded)
                {
                    var message = string.Join("; ", removeRolesResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to remove existing non-Admin roles: {message}");
                }
            }

            if (!currentRoles.Contains(UserRoles.Admin, StringComparer.Ordinal))
            {
                var addRoleResult = await userManager.AddToRoleAsync(existingUser, UserRoles.Admin);
                if (!addRoleResult.Succeeded)
                {
                    var message = string.Join("; ", addRoleResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to assign Admin role to existing user: {message}");
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var adminUser = new ApplicationUser
        {
            Id = IdGenerator.NewId(),
            Name = options.Name,
            Email = normalizedEmail,
            UserName = normalizedEmail,
            PhoneNumber = null,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await userManager.CreateAsync(adminUser, options.Password);
        if (!createResult.Succeeded)
        {
            var message = string.Join("; ", createResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create initial Admin user: {message}");
        }

        var assignResult = await userManager.AddToRoleAsync(adminUser, UserRoles.Admin);
        if (!assignResult.Succeeded)
        {
            var message = string.Join("; ", assignResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign Admin role to initial user: {message}");
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Seeded initial Admin user '{Email}'.", normalizedEmail);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
