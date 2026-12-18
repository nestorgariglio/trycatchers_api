using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// MongoDB read adapter for availability queries. Every query uses a projection so only the
/// fields needed to compute slots (activation flags, duration, schedule and busy time ranges)
/// travel from the server, as required by the agreements document.
/// </summary>
public sealed class MongoAvailabilityRepository(IMongoDatabase database) : IAvailabilityRepository
{
    private static readonly string[] BusyStatuses =
    [
        nameof(AppointmentStatus.Pending),
        nameof(AppointmentStatus.Completed)
    ];

    private readonly IMongoCollection<BsonDocument> _professionals =
        database.GetCollection<BsonDocument>(MongoCollections.Professionals);

    private readonly IMongoCollection<BsonDocument> _services =
        database.GetCollection<BsonDocument>(MongoCollections.Services);

    private readonly IMongoCollection<BsonDocument> _businessSettings =
        database.GetCollection<BsonDocument>(MongoCollections.BusinessSettings);

    private readonly IMongoCollection<BsonDocument> _appointments =
        database.GetCollection<BsonDocument>(MongoCollections.Appointments);

    public async Task<ProfessionalAvailability?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(professionalId, out var objectId))
        {
            return null;
        }

        var document = await _professionals
            .Find(Builders<BsonDocument>.Filter.Eq("_id", objectId))
            .Project(Builders<BsonDocument>.Projection.Include("isActive"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null
            ? null
            : new ProfessionalAvailability(objectId.ToString(), ReadBool(document, "isActive"));
    }

    public async Task<ServiceAvailability?> GetServiceAsync(
        string serviceId,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(serviceId, out var objectId))
        {
            return null;
        }

        var document = await _services
            .Find(Builders<BsonDocument>.Filter.Eq("_id", objectId))
            .Project(Builders<BsonDocument>.Projection
                .Include("durationMinutes")
                .Include("isActive"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null
            ? null
            : new ServiceAvailability(
                objectId.ToString(),
                ReadInt(document, "durationMinutes"),
                ReadBool(document, "isActive"));
    }

    public async Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var document = await _businessSettings
            .Find(Builders<BsonDocument>.Filter.Empty)
            .Project(Builders<BsonDocument>.Projection
                .Include("timezone")
                .Include("minCancellationHours")
                .Include("schedule"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : MapBusinessSettings(document);
    }

    public async Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(professionalId, out var objectId))
        {
            return [];
        }

        var filter =
            Builders<BsonDocument>.Filter.Eq("professional.id", objectId) &
            Builders<BsonDocument>.Filter.Eq(
                "date",
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) &
            Builders<BsonDocument>.Filter.In("status", BusyStatuses);

        var documents = await _appointments
            .Find(filter)
            .Project(Builders<BsonDocument>.Projection
                .Include("startTime")
                .Include("endTime"))
            .ToListAsync(cancellationToken);

        var intervals = new List<TimeRange>(documents.Count);

        foreach (var document in documents)
        {
            var start = ReadTime(document, "startTime");
            var end = ReadTime(document, "endTime");

            if (start is not null && end is not null && end > start)
            {
                intervals.Add(new TimeRange(start.Value, end.Value));
            }
        }

        return intervals;
    }

    internal static BusinessScheduleInfo MapBusinessSettings(BsonDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var timezone = ReadString(document, "timezone");
        var days = new List<BusinessScheduleDay>();

        if (document.TryGetValue("schedule", out var scheduleValue) &&
            scheduleValue is BsonArray schedule)
        {
            foreach (var dayDocument in schedule.OfType<BsonDocument>())
            {
                var shifts = new List<TimeRange>();

                if (dayDocument.TryGetValue("shifts", out var shiftsValue) &&
                    shiftsValue is BsonArray shiftArray)
                {
                    foreach (var shiftDocument in shiftArray.OfType<BsonDocument>())
                    {
                        var open = ReadTime(shiftDocument, "openTime");
                        var close = ReadTime(shiftDocument, "closeTime");

                        if (open is not null && close is not null && close > open)
                        {
                            shifts.Add(new TimeRange(open.Value, close.Value));
                        }
                    }
                }

                days.Add(new BusinessScheduleDay(
                    ReadInt(dayDocument, "dayOfWeek"),
                    ReadBool(dayDocument, "isOpen"),
                    shifts));
            }
        }

        return new BusinessScheduleInfo(timezone, days, ReadInt(document, "minCancellationHours"));
    }

    internal static TimeOnly? ReadTime(BsonValue? value)
    {
        if (value is null || value.IsBsonNull)
        {
            return null;
        }

        switch (value.BsonType)
        {
            case BsonType.String:
                return TimeOnly.TryParseExact(
                    value.AsString,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed)
                    ? parsed
                    : null;

            case BsonType.Int32:
            case BsonType.Int64:
            case BsonType.Double:
            case BsonType.Decimal128:
                var totalMinutes = (int)value.ToDouble();
                return totalMinutes is >= 0 and < 24 * 60
                    ? new TimeOnly(totalMinutes / 60, totalMinutes % 60)
                    : null;

            default:
                return null;
        }
    }

    private static TimeOnly? ReadTime(BsonDocument document, string field) =>
        document.TryGetValue(field, out var value) ? ReadTime(value) : null;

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

    private static int ReadInt(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return 0;
        }

        return value.IsNumeric ? (int)value.ToDouble() : 0;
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
