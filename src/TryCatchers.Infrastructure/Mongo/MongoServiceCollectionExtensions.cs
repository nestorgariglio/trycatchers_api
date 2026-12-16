using Microsoft.Extensions.DependencyInjection;

namespace TryCatchers.Infrastructure.Mongo;

public static class MongoServiceCollectionExtensions
{
    /// <summary>
    /// Registers the startup task that creates the MongoDB indexes required by the contracts.
    /// Must be called after the MongoDB client and database are registered, and before the seeds,
    /// so index creation runs before the first seed write.
    /// </summary>
    public static IServiceCollection AddMongoIndexes(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHostedService<MongoIndexHostedService>();
        return services;
    }
}
