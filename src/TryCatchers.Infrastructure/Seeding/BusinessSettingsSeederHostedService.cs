using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Creates the default singleton <c>business_settings</c> document when the collection is empty,
/// as required by the ERS idempotent initialization.
/// </summary>
internal sealed class BusinessSettingsSeederHostedService(
    IMongoDatabase database,
    ILogger<BusinessSettingsSeederHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = database.GetCollection<BsonDocument>(MongoCollections.BusinessSettings);

        var exists = await settings
            .Find(Builders<BsonDocument>.Filter.Empty)
            .Limit(1)
            .AnyAsync(cancellationToken);

        if (exists)
        {
            logger.LogDebug("Business settings seed skipped: the singleton document already exists.");
            return;
        }

        try
        {
            await settings.InsertOneAsync(BusinessSettingsDefaults.CreateDocument(), cancellationToken: cancellationToken);
            logger.LogInformation("Business settings seed created the default configuration.");
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Another instance seeded the singleton concurrently; the fixed _id is the arbiter.
            logger.LogDebug("Business settings seed skipped: the singleton document already exists.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
