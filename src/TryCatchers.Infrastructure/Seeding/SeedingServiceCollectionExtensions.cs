using Microsoft.Extensions.DependencyInjection;

namespace TryCatchers.Infrastructure.Seeding;

public static class SeedingServiceCollectionExtensions
{
    /// <summary>
    /// Registers schema migration and idempotent startup seeds in execution order.
    /// </summary>
    public static IServiceCollection AddSeeding(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHostedService<DatabaseMigrationHostedService>();
        services.AddHostedService<EfAdminSeederHostedService>();
        services.AddHostedService<EfBusinessSettingsSeederHostedService>();
        return services;
    }
}
