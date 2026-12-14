using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// MongoDB persistence adapter for the <c>users</c> collection.
/// </summary>
public sealed class MongoUserRepository(IMongoDatabase database) : IUserRepository
{
    private readonly IMongoCollection<BsonDocument> _users = database.GetCollection<BsonDocument>(MongoCollections.Users);

    public async Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.Eq("email", normalizedEmail);
        var document = await _users.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : MapToUser(document);
    }

    public async Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out var objectId))
        {
            return null;
        }

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);
        var document = await _users.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : MapToUser(document);
    }

    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var document = new BsonDocument
        {
            { "name", user.Name },
            { "email", user.Email },
            { "role", user.Role },
            { "isActive", user.IsActive },
            { "createdAt", user.CreatedAt }
        };

        if (user.Phone is not null)
        {
            document["phone"] = user.Phone;
        }

        document["passwordHash"] = user.PasswordHash;

        try
        {
            await _users.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new ConflictException("EMAIL_ALREADY_EXISTS", "A user with this email already exists.");
        }

        user.Id = document["_id"].AsObjectId.ToString();
        return user;
    }

    private static User MapToUser(BsonDocument document) => new()
    {
        Id = document["_id"].AsObjectId.ToString(),
        Name = document["name"].AsString,
        Email = document["email"].AsString,
        Phone = document.TryGetValue("phone", out var phoneValue) && !phoneValue.IsBsonNull
            ? phoneValue.AsString
            : null,
        PasswordHash = document["passwordHash"].AsString,
        Role = document["role"].AsString,
        IsActive = document["isActive"].AsBoolean,
        CreatedAt = document["createdAt"].ToUniversalTime()
    };
}
