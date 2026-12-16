using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Domain.Settings;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.BusinessSettings;

public sealed class BusinessSettingsRepository : IBusinessSettingsRepository
{
    private readonly IMongoCollection<BsonDocument> _collection;

    public BusinessSettingsRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<BsonDocument>(
            MongoCollections.BusinessSettings);
    }

    public async Task<TryCatchers.Domain.Settings.BusinessSettings?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var document = await _collection
            .Find(Builders<BsonDocument>.Filter.Empty)
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : MapToEntity(document);
    }

    public async Task UpdateBusinessSettingsAsync(
        TryCatchers.Domain.Settings.BusinessSettings businessSettings,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(businessSettings.Id, out var objectId))
            throw new InvalidOperationException("El identificador de configuración no es válido.");

        var filter = Builders<BsonDocument>.Filter.Eq("_id", objectId);

        var document = new BsonDocument
        {
            { "_id", objectId },
            { "businessName", businessSettings.BusinessName },
            { "timezone", businessSettings.Timezone },
            { "minCancellationHours", businessSettings.MinCancellationHours },
            { "schedule", new BsonArray(businessSettings.Schedule.Select(day =>
                new BsonDocument
                {
                    { "dayOfWeek", day.DayOfWeek },
                    { "isOpen", day.IsOpen },
                    { "shifts", new BsonArray(day.Shifts.Select(shift =>
                        new BsonDocument
                        {
                            { "openTime", shift.OpenTime },
                            { "closeTime", shift.CloseTime }
                        }))
                    }
                }))
            }
        };

        await _collection.ReplaceOneAsync(
            filter,
            document,
            cancellationToken: cancellationToken);
    }

    private static TryCatchers.Domain.Settings.BusinessSettings MapToEntity(
        BsonDocument document)
    {
        return new TryCatchers.Domain.Settings.BusinessSettings
        {
            Id = document["_id"].AsObjectId.ToString(),
            BusinessName = document.GetValue("businessName", "").AsString,
            Timezone = document.GetValue("timezone", "").AsString,
            MinCancellationHours = document.GetValue("minCancellationHours", 0).ToInt32(),
            Schedule = document.GetValue("schedule", new BsonArray())
                .AsBsonArray
                .Select(day => new BusinessDaySchedule
                {
                    DayOfWeek = day["dayOfWeek"].AsInt32,
                    IsOpen = day["isOpen"].AsBoolean,
                    Shifts = day["shifts"].AsBsonArray
                        .Select(shift => new BusinessShift
                        {
                            OpenTime = shift["openTime"].AsString,
                            CloseTime = shift["closeTime"].AsString
                        })
                        .ToList()
                })
                .ToList()
        };
    }
}
