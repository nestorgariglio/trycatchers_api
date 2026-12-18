using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Domain.Services;
using TryCatchers.Infrastructure.Mongo;
using System.Text.RegularExpressions;

namespace TryCatchers.Infrastructure.Repositories;

public sealed class MongoServiceRepository(IMongoDatabase database) : IServiceRepository
{
    private readonly IMongoCollection<BsonDocument> _services =
        database.GetCollection<BsonDocument>(MongoCollections.Services);

    private readonly IMongoCollection<BsonDocument> _categories =
        database.GetCollection<BsonDocument>(MongoCollections.ServiceCategories);

    public async Task<IReadOnlyList<Service>> ListAsync(
     string? search,
     string? categoryId,
     bool includeInactive,
     CancellationToken cancellationToken = default)
    {
        var filters = new List<FilterDefinition<BsonDocument>>();

        if (!includeInactive)
            filters.Add(Builders<BsonDocument>.Filter.Eq("isActive", true));

        if (!string.IsNullOrWhiteSpace(categoryId))
            filters.Add(Builders<BsonDocument>.Filter.Eq("categoryId", categoryId.Trim()));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = new BsonRegularExpression(Regex.Escape(search.Trim()), "i");

            filters.Add(Builders<BsonDocument>.Filter.Or(
                Builders<BsonDocument>.Filter.Regex("name", pattern),
                Builders<BsonDocument>.Filter.Regex("description", pattern)));
        }

        var filter = filters.Count == 0
            ? Builders<BsonDocument>.Filter.Empty
            : Builders<BsonDocument>.Filter.And(filters);

        var documents = await _services.Find(filter)
            .Sort(Builders<BsonDocument>.Sort.Ascending("name"))
            .ToListAsync(cancellationToken);

        var categoryIds = documents
    .Select(document => ReadString(document, "categoryId"))
    .Where(id => ObjectId.TryParse(id, out _))
    .Select(id => ObjectId.Parse(id))
    .Distinct()
    .ToList();

        var categoryFilter = Builders<BsonDocument>.Filter.In("_id", categoryIds);

        var categories = await _categories
            .Find(categoryFilter)
            .ToListAsync(cancellationToken);

        var categoryNames = categories.ToDictionary(
            category => category["_id"].AsObjectId.ToString(),
            category => category.GetValue("name", string.Empty).AsString);

        var services = new List<Service>();

        foreach (var document in documents)
        {
            var service = MapToService(document);

            service.CategoryName = categoryNames.TryGetValue(
                service.CategoryId,
                out var categoryName)
                    ? categoryName
                    : string.Empty;

            services.Add(service);
        }

        return services;
    }

    public async Task<Service> CreateAsync(
        Service service,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(service);

        service.CategoryName = await GetCategoryNameAsync(
            service.CategoryId,
            cancellationToken);

        var document = new BsonDocument
        {
            { "categoryId", service.CategoryId },
            { "name", service.Name },
            { "description", service.Description },
            { "durationMinutes", service.DurationMinutes },
            { "price", BsonDecimal128.Create(service.Price) },
            { "isActive", true }
        };

        await _services.InsertOneAsync(
            document,
            cancellationToken: cancellationToken);

        service.Id = document["_id"].AsObjectId.ToString();
        service.IsActive = true;

        return service;
    }

    public async Task<Service?> UpdateAsync(
        string id,
        string categoryId,
        string name,
        string description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var objectId))
            return null;

        var categoryName = await GetCategoryNameAsync(
            categoryId,
            cancellationToken);

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);

        var update = Builders<BsonDocument>.Update
            .Set("categoryId", categoryId)
            .Set("name", name)
            .Set("description", description)
            .Set("durationMinutes", durationMinutes)
            .Set("price", BsonDecimal128.Create(price));

        var options = new FindOneAndUpdateOptions<BsonDocument>
        {
            ReturnDocument = ReturnDocument.After
        };

        var updated = await _services.FindOneAndUpdateAsync(
            filter,
            update,
            options,
            cancellationToken);

        if (updated is null)
            return null;

        var service = MapToService(updated);
        service.CategoryName = categoryName;

        return service;
    }

    public async Task<Service?> UpdateStatusAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var objectId))
            return null;

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);
        var update = Builders<BsonDocument>.Update.Set("isActive", isActive);

        var options = new FindOneAndUpdateOptions<BsonDocument>
        {
            ReturnDocument = ReturnDocument.After
        };

        var updated = await _services.FindOneAndUpdateAsync(
            filter,
            update,
            options,
            cancellationToken);

        if (updated is null)
            return null;

        var service = MapToService(updated);

        service.CategoryName = await GetCategoryNameAsync(
            service.CategoryId,
            cancellationToken);

        return service;
    }

    private async Task<string> GetCategoryNameAsync(
        string categoryId,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(categoryId, out var objectId))
        {
            throw new NotFoundException(
                "CATEGORY_NOT_FOUND",
                "Category not found.");
        }

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);

        var category = await _categories
            .Find(filter)
            .FirstOrDefaultAsync(cancellationToken);

        if (category is null)
        {
            throw new NotFoundException(
                "CATEGORY_NOT_FOUND",
                "Category not found.");
        }

        return category.GetValue("name", string.Empty).AsString;
    }

    private static Service MapToService(BsonDocument document)
    {
        return new Service
        {
            Id = document["_id"].AsObjectId.ToString(),
            CategoryId = ReadString(document, "categoryId"),
            Name = ReadString(document, "name"),
            Description = ReadString(document, "description"),
            DurationMinutes = document.GetValue("durationMinutes", 0).ToInt32(),
            Price = ReadDecimal(document, "price"),
            IsActive = document.GetValue("isActive", false).ToBoolean()
        };
    }

    private static string ReadString(BsonDocument document, string field)
    {
        var value = document.GetValue(field, BsonNull.Value);
        return value.IsString ? value.AsString : string.Empty;
    }

    private static decimal ReadDecimal(BsonDocument document, string field)
    {
        var value = document.GetValue(field, BsonNull.Value);

        return value.BsonType switch
        {
            BsonType.Decimal128 => (decimal)value.AsDecimal128,
            BsonType.Double => (decimal)value.AsDouble,
            BsonType.Int32 => value.AsInt32,
            BsonType.Int64 => value.AsInt64,
            _ => 0
        };
    }
}
