using MongoDB.Bson;
using MongoDB.Driver;

namespace TryCatchers.Api.Infrastructure.Mongo
{
    public static class MongoIndexInitializer
    {
        public static async Task EnsureIndexesAsync(IMongoDatabase database, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(database);

            await EnsureAsync(database, MongoCollections.Users, cancellationToken,
                Unique("email", "ux_users_email"));

            await EnsureAsync(database, MongoCollections.ServiceCategories, cancellationToken,
                Unique("name", "ux_service_categories_name"));

            await EnsureAsync(database, MongoCollections.Services, cancellationToken,
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("categoryId").Ascending("isActive"),
                    new CreateIndexOptions { Name = "ix_services_category_active" }));

            await EnsureAsync(database, MongoCollections.Professionals, cancellationToken,
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("isActive"),
                    new CreateIndexOptions { Name = "ix_professionals_active" }));

            await EnsureAsync(database, MongoCollections.Appointments, cancellationToken,
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys
                        .Ascending("professional.id").Ascending("date").Ascending("status"),
                    new CreateIndexOptions { Name = "ix_appointments_professional_date_status" }),
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("client.userId").Descending("date"),
                    new CreateIndexOptions { Name = "ix_appointments_client_date" }),
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("createdByUserId").Descending("date"),
                    new CreateIndexOptions { Name = "ix_appointments_createdBy_date" }),
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("date").Ascending("status"),
                    new CreateIndexOptions { Name = "ix_appointments_date_status" }));
        }

        private static Task EnsureAsync(
            IMongoDatabase database,
            string collection,
            CancellationToken cancellationToken,
            params CreateIndexModel<BsonDocument>[] indexes)
            => database.GetCollection<BsonDocument>(collection).Indexes.CreateManyAsync(indexes, cancellationToken);

        private static CreateIndexModel<BsonDocument> Unique(string field, string name)
            => new(
                Builders<BsonDocument>.IndexKeys.Ascending(field),
                new CreateIndexOptions { Name = name, Unique = true });
    }
}
