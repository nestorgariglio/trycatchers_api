using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Ensures the PostgreSQL schema is migrated (or created for non-Npgsql test providers)
/// before seeders execute.
/// </summary>
internal sealed class DatabaseMigrationHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<DatabaseMigrationHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (dbContext.Database.IsNpgsql())
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
            logger.LogInformation("Applied pending EF Core PostgreSQL migrations.");
            return;
        }

        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        logger.LogInformation("Ensured database schema for non-PostgreSQL provider.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
