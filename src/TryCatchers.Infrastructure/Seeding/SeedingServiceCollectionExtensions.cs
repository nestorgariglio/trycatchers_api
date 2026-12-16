using Microsoft.Extensions.DependencyInjection;

namespace TryCatchers.Infrastructure.Seeding;

public static class SeedingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the idempotent startup seeds (initial Admin and default business settings).
    /// Must be called after <c>AddMongoIndexes</c> so the index hosted service runs first.
    /// </summary>
    public static IServiceCollection AddSeeding(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHostedService<AdminSeederHostedService>();
        services.AddHostedService<BusinessSettingsSeederHostedService>();
        return services;
    }
}
