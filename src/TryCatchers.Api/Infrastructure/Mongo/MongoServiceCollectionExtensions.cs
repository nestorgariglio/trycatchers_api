using MongoDB.Driver;

namespace TryCatchers.Api.Infrastructure.Mongo;

public static class MongoServiceCollectionExtensions
{
    public static IServiceCollection AddMongo(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var options = new MongoOptions
        {
            ConnectionString = configuration[MongoOptions.ConnectionStringKey] ?? string.Empty,
            DatabaseName = configuration[MongoOptions.DatabaseNameKey] ?? string.Empty
        };

        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            throw new InvalidOperationException(
                $"Missing required configuration '{MongoOptions.ConnectionStringKey}'.");
        }

        if (string.IsNullOrWhiteSpace(options.DatabaseName))
        {
            throw new InvalidOperationException(
                $"Missing required configuration '{MongoOptions.DatabaseNameKey}'.");
        }

        services.AddSingleton(options);
        services.AddSingleton<IMongoClient>(_ => new MongoClient(options.ConnectionString));
        services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(options.DatabaseName));
        services.AddHostedService<MongoIndexHostedService>();

        return services;
    }
}
