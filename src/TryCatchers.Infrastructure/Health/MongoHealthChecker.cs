using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Health;

namespace TryCatchers.Infrastructure.Health;

/// <summary>
/// Pings the configured MongoDB database with a bounded timeout.
/// </summary>
public sealed class MongoHealthChecker(IMongoDatabase database, ILogger<MongoHealthChecker> logger) : IMongoHealthChecker
{
    private static readonly BsonDocument PingCommand = new("ping", 1);

    public async Task<bool> PingAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            await database.RunCommandAsync<BsonDocument>(PingCommand, cancellationToken: timeoutCts.Token);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "MongoDB health check ping failed.");
            return false;
        }
    }
}
