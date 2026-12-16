using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Professionals;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// MongoDB persistence adapter for the <c>professionals</c> collection.
/// </summary>
public sealed class MongoProfessionalRepository(IMongoDatabase database) : IProfessionalRepository
{
    private readonly IMongoCollection<BsonDocument> _professionals =
        database.GetCollection<BsonDocument>(MongoCollections.Professionals);

    public async Task<IReadOnlyList<Professional>> ListAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var filter = includeInactive
            ? Builders<BsonDocument>.Filter.Empty
            : Builders<BsonDocument>.Filter.Eq("isActive", true);

        var sort = Builders<BsonDocument>.Sort.Ascending("name").Ascending("_id");
        var documents = await _professionals.Find(filter).Sort(sort).ToListAsync(cancellationToken);
        return documents.Select(MapToProfessional).ToList();
    }

    public async Task<Professional> CreateAsync(
        Professional professional,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(professional);

        var document = new BsonDocument
        {
            { "name", professional.Name },
            { "specialty", professional.Specialty },
            { "phone", professional.Phone },
            { "isActive", professional.IsActive }
        };

        await _professionals.InsertOneAsync(document, cancellationToken: cancellationToken);
        professional.Id = document["_id"].AsObjectId.ToString();
        return professional;
    }

    public Task<Professional?> UpdateAsync(
        string id,
        string name,
        string specialty,
        string phone,
        CancellationToken cancellationToken = default)
    {
        var update = Builders<BsonDocument>.Update
            .Set("name", name)
            .Set("specialty", specialty)
            .Set("phone", phone);

        return FindOneAndUpdateByIdAsync(id, update, cancellationToken);
    }

    public Task<Professional?> UpdateStatusAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var update = Builders<BsonDocument>.Update.Set("isActive", isActive);
        return FindOneAndUpdateByIdAsync(id, update, cancellationToken);
    }

    private async Task<Professional?> FindOneAndUpdateByIdAsync(
        string id,
        UpdateDefinition<BsonDocument> update,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out var objectId))
        {
            return null;
        }

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);
        var options = new FindOneAndUpdateOptions<BsonDocument>
        {
            ReturnDocument = ReturnDocument.After
        };

        var updated = await _professionals.FindOneAndUpdateAsync(filter, update, options, cancellationToken);
        return updated is null ? null : MapToProfessional(updated);
    }

    internal static Professional MapToProfessional(BsonDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return new Professional
        {
            Id = ReadObjectId(document),
            Name = ReadString(document, "name"),
            Specialty = ReadString(document, "specialty"),
            Phone = ReadString(document, "phone"),
            IsActive = ReadBool(document, "isActive")
        };
    }

    private static string ReadObjectId(BsonDocument document)
    {
        if (!document.TryGetValue("_id", out var value) || value.IsBsonNull)
        {
            return string.Empty;
        }

        return value.BsonType switch
        {
            BsonType.ObjectId => value.AsObjectId.ToString(),
            BsonType.String => value.AsString,
            _ => value.ToString() ?? string.Empty
        };
    }

    private static string ReadString(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return string.Empty;
        }

        return value.BsonType == BsonType.String
            ? value.AsString
            : value.ToString() ?? string.Empty;
    }

    private static bool ReadBool(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return false;
        }

        return value.BsonType == BsonType.Boolean && value.AsBoolean;
    }
}
