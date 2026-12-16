using System.Reflection;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using TryCatchers.Domain.Professionals;
using TryCatchers.Infrastructure.Mongo;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Api.Tests.Professionals;

public class MongoProfessionalRepositoryTests
{
    [Fact]
    public void MapToProfessional_HandlesValidDocument_AndMissingOrNullFieldsSafely()
    {
        var id = ObjectId.GenerateNewId();
        var validDoc = new BsonDocument
        {
            { "_id", id },
            { "name", "Lucas Mendez" },
            { "specialty", "Barbero Master" },
            { "phone", "+54 379 4521889" },
            { "isActive", true }
        };

        var mappedValid = MongoProfessionalRepository.MapToProfessional(validDoc);
        Assert.Equal(id.ToString(), mappedValid.Id);
        Assert.Equal("Lucas Mendez", mappedValid.Name);
        Assert.Equal("Barbero Master", mappedValid.Specialty);
        Assert.Equal("+54 379 4521889", mappedValid.Phone);
        Assert.True(mappedValid.IsActive);

        var partialOrNullDoc = new BsonDocument
        {
            { "_id", BsonNull.Value },
            { "name", "Solo Nombre" },
            { "specialty", BsonNull.Value },
            { "isActive", BsonNull.Value }
        };

        var mappedSafe = MongoProfessionalRepository.MapToProfessional(partialOrNullDoc);
        Assert.Equal(string.Empty, mappedSafe.Id);
        Assert.Equal("Solo Nombre", mappedSafe.Name);
        Assert.Equal(string.Empty, mappedSafe.Specialty);
        Assert.Equal(string.Empty, mappedSafe.Phone);
        Assert.False(mappedSafe.IsActive);
    }

    [Fact]
    public async Task Repository_TargetsProfessionalsCollection_ShortCircuitsInvalidIds_AndRendersExpectedMongoOperations()
    {
        var state = new FakeMongoState();
        var database = DatabaseProxy.Create(state);
        var repository = new MongoProfessionalRepository(database);

        Assert.Equal(MongoCollections.Professionals, state.RequestedCollection);

        Assert.Null(await repository.UpdateAsync("not-an-object-id", "Name", "Spec", "123456"));
        Assert.Null(await repository.UpdateStatusAsync("not-an-object-id", false));
        Assert.Equal(0, state.CollectionCalls);

        var entity = new Professional
        {
            Name = "Valentina Rios",
            Specialty = "Cosmetologa",
            Phone = "3794112233",
            IsActive = true
        };
        var created = await repository.CreateAsync(entity);
        Assert.True(ObjectId.TryParse(created.Id, out var createdOid));
        Assert.NotNull(state.LastInserted);
        Assert.Equal("Valentina Rios", state.LastInserted!["name"].AsString);
        Assert.True(state.LastInserted["isActive"].AsBoolean);

        state.NextFindOneAndUpdateResult = new BsonDocument
        {
            { "_id", createdOid },
            { "name", "Valentina Updated" },
            { "specialty", "Dermatocosmiatra" },
            { "phone", "3794999999" },
            { "isActive", false }
        };
        var updated = await repository.UpdateAsync(created.Id, "Valentina Updated", "Dermatocosmiatra", "3794999999");
        Assert.NotNull(updated);
        Assert.False(updated.IsActive);
        Assert.NotNull(state.LastRenderedUpdate);
        var setDoc = state.LastRenderedUpdate!["$set"].AsBsonDocument;
        Assert.Equal("Valentina Updated", setDoc["name"].AsString);
        Assert.Equal("Dermatocosmiatra", setDoc["specialty"].AsString);
        Assert.Equal("3794999999", setDoc["phone"].AsString);
        Assert.False(setDoc.Contains("isActive"));

        state.NextFindOneAndUpdateResult = new BsonDocument
        {
            { "_id", createdOid },
            { "name", "Valentina Updated" },
            { "specialty", "Dermatocosmiatra" },
            { "phone", "3794999999" },
            { "isActive", true }
        };
        var toggled = await repository.UpdateStatusAsync(created.Id, true);
        Assert.NotNull(toggled);
        Assert.True(toggled.IsActive);
        var statusSet = state.LastRenderedUpdate["$set"].AsBsonDocument;
        Assert.True(statusSet["isActive"].AsBoolean);
        Assert.Single(statusSet);

        state.NextFindResults = [state.NextFindOneAndUpdateResult];
        var activeList = await repository.ListAsync(includeInactive: false);
        Assert.Single(activeList);
        Assert.Equal(new BsonDocument("isActive", true), state.LastRenderedFilter);
        Assert.Equal(new BsonDocument { { "name", 1 }, { "_id", 1 } }, state.LastRenderedSort);

        _ = await repository.ListAsync(includeInactive: true);
        Assert.Equal(new BsonDocument(), state.LastRenderedFilter);
    }

    private sealed class FakeMongoState
    {
        public string? RequestedCollection { get; set; }
        public int CollectionCalls { get; set; }
        public BsonDocument? LastInserted { get; set; }
        public BsonDocument? LastRenderedFilter { get; set; }
        public BsonDocument? LastRenderedSort { get; set; }
        public BsonDocument? LastRenderedUpdate { get; set; }
        public BsonDocument? NextFindOneAndUpdateResult { get; set; }
        public List<BsonDocument> NextFindResults { get; set; } = [];
    }

    private class DatabaseProxy : DispatchProxy
    {
        private FakeMongoState _state = null!;
        private IMongoCollection<BsonDocument> _collection = null!;

        public static IMongoDatabase Create(FakeMongoState state)
        {
            var proxy = Create<IMongoDatabase, DatabaseProxy>();
            var typed = (DatabaseProxy)(object)proxy;
            typed._state = state;
            typed._collection = CollectionProxy.Create(state);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IMongoDatabase.GetCollection))
            {
                _state.RequestedCollection = args?[0] as string;
                return _collection;
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private class CollectionProxy : DispatchProxy
    {
        private FakeMongoState _state = null!;

        public static IMongoCollection<BsonDocument> Create(FakeMongoState state)
        {
            var proxy = Create<IMongoCollection<BsonDocument>, CollectionProxy>();
            ((CollectionProxy)(object)proxy)._state = state;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            _state.CollectionCalls++;
            var serializer = BsonSerializer.LookupSerializer<BsonDocument>();
            var registry = BsonSerializer.SerializerRegistry;

            switch (targetMethod?.Name)
            {
                case nameof(IMongoCollection<BsonDocument>.InsertOneAsync):
                {
                    var doc = (BsonDocument)args![0]!;
                    if (!doc.Contains("_id"))
                    {
                        doc["_id"] = ObjectId.GenerateNewId();
                    }

                    _state.LastInserted = doc;
                    return Task.CompletedTask;
                }
                case nameof(IMongoCollection<BsonDocument>.FindOneAndUpdateAsync):
                {
                    var filter = (FilterDefinition<BsonDocument>)args![0]!;
                    var update = (UpdateDefinition<BsonDocument>)args[1]!;
                    _state.LastRenderedFilter = filter.Render(new RenderArgs<BsonDocument>(serializer, registry));
                    _state.LastRenderedUpdate = update.Render(new RenderArgs<BsonDocument>(serializer, registry)).AsBsonDocument;
                    return Task.FromResult(_state.NextFindOneAndUpdateResult!);
                }
                case nameof(IMongoCollection<BsonDocument>.FindAsync):
                {
                    var filter = (FilterDefinition<BsonDocument>)args![0]!;
                    var findOptions = (FindOptions<BsonDocument, BsonDocument>?)args[1];
                    _state.LastRenderedFilter = filter.Render(new RenderArgs<BsonDocument>(serializer, registry));
                    if (findOptions?.Sort is not null)
                    {
                        _state.LastRenderedSort = findOptions.Sort.Render(new RenderArgs<BsonDocument>(serializer, registry));
                    }

                    var cursor = CursorProxy.Create(_state.NextFindResults);
                    return Task.FromResult(cursor);
                }
                case "get_DocumentSerializer":
                    return serializer;
                case "get_Settings":
                    return new MongoCollectionSettings();
                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }
    }

    private class CursorProxy : DispatchProxy
    {
        private List<BsonDocument> _items = [];
        private int _index = -1;

        public static IAsyncCursor<BsonDocument> Create(List<BsonDocument> items)
        {
            var proxy = Create<IAsyncCursor<BsonDocument>, CursorProxy>();
            ((CursorProxy)(object)proxy)._items = items;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case nameof(IAsyncCursor<BsonDocument>.MoveNextAsync):
                    _index++;
                    return Task.FromResult(_index == 0);
                case nameof(IAsyncCursor<BsonDocument>.MoveNext):
                    _index++;
                    return _index == 0;
                case "get_Current":
                    return _index == 0 ? _items : Enumerable.Empty<BsonDocument>();
                case nameof(IDisposable.Dispose):
                    return null;
                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }
    }
}
