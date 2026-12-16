using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Creates the initial <c>Admin</c> user when the <c>users</c> collection has none, as required by
/// the ERS (idempotent seed from environment configuration). Runs after the index hosted service,
/// so the unique index on <c>users.email</c> already exists when the first write happens.
/// </summary>
internal sealed class AdminSeederHostedService(
    IMongoDatabase database,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<AdminSeederHostedService> logger) : IHostedService
{
    private static readonly PasswordHasher<BsonDocument> PasswordHasher = new();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var seed = AdminSeedOptions.FromConfiguration(configuration);
        if (!seed.IsConfigured)
        {
            const string message =
                "Admin seed skipped: SEED_ADMIN_EMAIL, SEED_ADMIN_PASSWORD and SEED_ADMIN_NAME must be configured.";

            if (environment.IsProduction())
            {
                throw new InvalidOperationException(message);
            }

            logger.LogWarning("{Message}", message);
            return;
        }

        var email = seed.Email.ToLowerInvariant();

        try
        {
            var users = database.GetCollection<BsonDocument>(MongoCollections.Users);

            var adminExists = await users
                .Find(Builders<BsonDocument>.Filter.Eq("role", UserRoles.Admin))
                .Limit(1)
                .AnyAsync(cancellationToken);

            if (adminExists)
            {
                logger.LogDebug("Admin seed skipped: an Admin user already exists.");
                return;
            }

            var document = new BsonDocument
            {
                { "name", seed.Name },
                { "email", email },
                { "role", UserRoles.Admin },
                { "isActive", true },
                { "createdAt", DateTime.UtcNow }
            };
            document["passwordHash"] = PasswordHasher.HashPassword(document, seed.Password);

            await users.InsertOneAsync(document, cancellationToken: cancellationToken);
            logger.LogInformation("Admin seed created the initial Admin user {Email}.", email);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Another instance seeded the same address concurrently; the unique index on email is the arbiter.
            logger.LogDebug("Admin seed skipped: user {Email} already exists.", email);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
