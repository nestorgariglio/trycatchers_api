using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Mongo;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// MongoDB persistence adapter for appointment creation. Business settings and busy intervals
/// are delegated to <see cref="IAvailabilityRepository"/> so both endpoints share the same
/// projection and time parsing rules.
/// </summary>
public sealed class MongoAppointmentRepository(
    IMongoDatabase database,
    IAvailabilityRepository availabilityRepository) : IAppointmentRepository
{
    private readonly IMongoCollection<BsonDocument> _professionals =
        database.GetCollection<BsonDocument>(MongoCollections.Professionals);

    private readonly IMongoCollection<BsonDocument> _services =
        database.GetCollection<BsonDocument>(MongoCollections.Services);

    private readonly IMongoCollection<BsonDocument> _appointments =
        database.GetCollection<BsonDocument>(MongoCollections.Appointments);

    public async Task<AppointmentProfessionalInfo?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(professionalId, out var objectId))
        {
            return null;
        }

        var document = await _professionals
            .Find(Builders<BsonDocument>.Filter.Eq("_id", objectId))
            .Project(Builders<BsonDocument>.Projection
                .Include("name")
                .Include("isActive"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null
            ? null
            : new AppointmentProfessionalInfo(
                objectId.ToString(),
                ReadString(document, "name"),
                ReadBool(document, "isActive"));
    }

    public async Task<AppointmentServiceInfo?> GetServiceAsync(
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
                .Include("name")
                .Include("durationMinutes")
                .Include("price")
                .Include("isActive"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null
            ? null
            : new AppointmentServiceInfo(
                objectId.ToString(),
                ReadString(document, "name"),
                ReadInt(document, "durationMinutes"),
                ReadDecimal(document, "price"),
                ReadBool(document, "isActive"));
    }

    public Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default) =>
        availabilityRepository.GetBusinessSettingsAsync(cancellationToken);

    public Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default) =>
        availabilityRepository.GetBusyIntervalsAsync(professionalId, date, cancellationToken);

    public async Task<Appointment> CreateAsync(
        Appointment appointment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        var document = MapToDocument(appointment);
        await _appointments.InsertOneAsync(document, cancellationToken: cancellationToken);

        appointment.Id = document["_id"].AsObjectId.ToString();
        return appointment;
    }

    internal static BsonDocument MapToDocument(Appointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        var service = new BsonDocument
        {
            { "id", ObjectId.Parse(appointment.Service.Id) },
            { "name", appointment.Service.Name },
            { "durationMinutes", appointment.Service.DurationMinutes },
            { "price", new BsonDecimal128(appointment.Service.Price) }
        };

        var professional = new BsonDocument
        {
            { "id", ObjectId.Parse(appointment.Professional.Id) },
            { "name", appointment.Professional.Name }
        };

        var client = new BsonDocument
        {
            { "userId", ToObjectIdOrNull(appointment.Client.UserId) },
            { "name", appointment.Client.Name },
            { "phone", appointment.Client.Phone }
        };

        return new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() },
            { "date", appointment.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
            { "startTime", appointment.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture) },
            { "endTime", appointment.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture) },
            { "service", service },
            { "professional", professional },
            { "client", client },
            { "source", appointment.Source.ToString() },
            { "createdByUserId", ObjectId.Parse(appointment.CreatedByUserId) },
            { "status", appointment.Status.ToString() },
            { "paymentMethod", ToStringOrNull(appointment.PaymentMethod?.ToString()) },
            { "completedByUserId", ToObjectIdOrNull(appointment.CompletedByUserId) },
            { "cancelledByUserId", ToObjectIdOrNull(appointment.CancelledByUserId) },
            { "createdAt", appointment.CreatedAt },
            { "updatedAt", appointment.UpdatedAt }
        };
    }

    private static BsonValue ToObjectIdOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? BsonNull.Value : ObjectId.Parse(value);

    private static BsonValue ToStringOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? BsonNull.Value : value;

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

    private static decimal ReadDecimal(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return 0m;
        }

        return value.BsonType switch
        {
            BsonType.Decimal128 => Decimal128.ToDecimal(value.AsDecimal128),
            BsonType.Double => (decimal)value.AsDouble,
            BsonType.Int32 => value.AsInt32,
            BsonType.Int64 => value.AsInt64,
            _ => 0m
        };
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
