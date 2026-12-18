using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Ensures the singleton default <c>business_settings</c> configuration exists on startup.
/// </summary>
internal sealed class EfBusinessSettingsSeederHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<EfBusinessSettingsSeederHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (await dbContext.BusinessSettings.AnyAsync(cancellationToken))
        {
            return;
        }

        dbContext.BusinessSettings.Add(BusinessSettingsDefaults.CreateEntity());
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded default BusinessSettings row.");
        }
        catch (DbUpdateException)
        {
            if (!await dbContext.BusinessSettings.AnyAsync(cancellationToken))
            {
                throw;
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
