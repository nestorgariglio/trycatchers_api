using MongoDB.Driver;

namespace TryCatchers.Api.Infrastructure.Mongo;

/// <summary>
/// Creates the MongoDB indexes required by the agreed collection invariants before the
/// application starts accepting requests. Hosted services start before Kestrel listens,
/// so no write can reach a collection without its indexes in place.
/// </summary>
internal sealed class MongoIndexHostedService(
    IMongoDatabase database,
    IHostEnvironment environment,
    ILogger<MongoIndexHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await MongoIndexInitializer.EnsureIndexesAsync(database, cancellationToken);
            logger.LogInformation(
                "MongoDB indexes ensured for database {DatabaseName}.",
                database.DatabaseNamespace.DatabaseName);
        }
        catch (Exception exception) when (!environment.IsProduction())
        {
            logger.LogError(
                exception,
                "MongoDB indexes could not be created for database {DatabaseName}. Continuing outside production.",
                database.DatabaseNamespace.DatabaseName);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
