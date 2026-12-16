using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Domain.ServiceCategories;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Repositories;

public sealed class MongoServiceCategoryRepository(IMongoDatabase database)
    : IServiceCategoryRepository
{
    private readonly IMongoCollection<BsonDocument> _categories =
        database.GetCollection<BsonDocument>(MongoCollections.ServiceCategories);

    private readonly IMongoCollection<BsonDocument> _services =
        database.GetCollection<BsonDocument>(MongoCollections.Services);

    public async Task<IReadOnlyList<ServiceCategory>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var sort = Builders<BsonDocument>.Sort.Ascending("name");

        var documents = await _categories
            .Find(Builders<BsonDocument>.Filter.Empty)
            .Sort(sort)
            .ToListAsync(cancellationToken);

        return documents.Select(MapToCategory).ToList();
    }

    public async Task<ServiceCategory?> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var objectId))
            return null;

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);

        var document = await _categories
            .Find(filter)
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : MapToCategory(document);
    }

    public async Task<ServiceCategory> CreateAsync(
        ServiceCategory category,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(category);

        var document = new BsonDocument
        {
            { "name", category.Name }
        };

        try
        {
            await _categories.InsertOneAsync(
                document,
                cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception)
            when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new ConflictException(
                "CATEGORY_ALREADY_EXISTS",
                "A category with this name already exists.");
        }

        category.Id = document["_id"].AsObjectId.ToString();

        return category;
    }

    public async Task<ServiceCategory?> UpdateAsync(
        string id,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var objectId))
            return null;

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);
        var update = Builders<BsonDocument>.Update.Set("name", name);

        var options = new FindOneAndUpdateOptions<BsonDocument>
        {
            ReturnDocument = ReturnDocument.After
        };

        try
        {
            var updated = await _categories.FindOneAndUpdateAsync(
                filter,
                update,
                options,
                cancellationToken);

            return updated is null ? null : MapToCategory(updated);
        }
        catch (MongoWriteException exception)
            when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new ConflictException(
                "CATEGORY_ALREADY_EXISTS",
                "A category with this name already exists.");
        }
    }

    public async Task<bool> DeleteAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var objectId))
            return false;

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);

        var result = await _categories.DeleteOneAsync(
            filter,
            cancellationToken);

        return result.DeletedCount > 0;
    }

    public async Task<bool> HasServicesAsync(
        string categoryId,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.Eq("categoryId", categoryId);

        return await _services.Find(filter).AnyAsync(cancellationToken);
    }

    private static ServiceCategory MapToCategory(BsonDocument document)
    {
        return new ServiceCategory
        {
            Id = document["_id"].AsObjectId.ToString(),
            Name = document.GetValue("name", string.Empty).AsString
        };
    }
}
