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

    public async Task<Appointment?> GetByIdAsync(
        string appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(appointmentId, out var objectId))
        {
            return null;
        }

        using var cursor = await _appointments.FindAsync(
            Builders<BsonDocument>.Filter.Eq("_id", objectId),
            cancellationToken: cancellationToken);

        var document = await cursor.FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : MapToAppointment(document);
    }

    public async Task<bool> TryTransitionAsync(
        string appointmentId,
        AppointmentStatus expectedStatus,
        AppointmentStatus newStatus,
        PaymentMethod? paymentMethod,
        string? completedByUserId,
        string? cancelledByUserId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(appointmentId, out var objectId))
        {
            return false;
        }

        // Optimistic concurrency on the expected status: the transition only applies while
        // the stored appointment is still Pending, preventing double completion or cancellation.
        var filter =
            Builders<BsonDocument>.Filter.Eq("_id", objectId) &
            Builders<BsonDocument>.Filter.Eq("status", expectedStatus.ToString());

        var update = Builders<BsonDocument>.Update
            .Set("status", newStatus.ToString())
            .Set("updatedAt", updatedAt);

        if (paymentMethod.HasValue)
        {
            update = update.Set("paymentMethod", paymentMethod.Value.ToString());
        }

        if (!string.IsNullOrWhiteSpace(completedByUserId))
        {
            update = update.Set("completedByUserId", ToObjectIdOrNull(completedByUserId));
        }

        if (!string.IsNullOrWhiteSpace(cancelledByUserId))
        {
            update = update.Set("cancelledByUserId", ToObjectIdOrNull(cancelledByUserId));
        }

        var options = new FindOneAndUpdateOptions<BsonDocument>
        {
            ReturnDocument = ReturnDocument.After
        };

        var updated = await _appointments.FindOneAndUpdateAsync(
            filter,
            update,
            options,
            cancellationToken);

        return updated is not null;
    }

    internal static Appointment MapToAppointment(BsonDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var service = ReadSubDocument(document, "service");
        var professional = ReadSubDocument(document, "professional");
        var client = ReadSubDocument(document, "client");

        return new Appointment
        {
            Id = ReadObjectIdString(document, "_id"),
            Date = ReadDate(document, "date"),
            StartTime = ReadTime(document, "startTime"),
            EndTime = ReadTime(document, "endTime"),
            Service = service is null
                ? new AppointmentServiceSnapshot(string.Empty, string.Empty, 0, 0m)
                : new AppointmentServiceSnapshot(
                    ReadObjectIdString(service, "id"),
                    ReadString(service, "name"),
                    ReadInt(service, "durationMinutes"),
                    ReadDecimal(service, "price")),
            Professional = professional is null
                ? new AppointmentProfessionalSnapshot(string.Empty, string.Empty)
                : new AppointmentProfessionalSnapshot(
                    ReadObjectIdString(professional, "id"),
                    ReadString(professional, "name")),
            Client = client is null
                ? new AppointmentClientSnapshot(null, string.Empty, string.Empty)
                : new AppointmentClientSnapshot(
                    ReadNullableObjectIdString(client, "userId"),
                    ReadString(client, "name"),
                    ReadString(client, "phone")),
            Source = ReadEnum(document, "source", AppointmentSource.Web),
            CreatedByUserId = ReadObjectIdString(document, "createdByUserId"),
            Status = ReadEnum(document, "status", AppointmentStatus.Pending),
            PaymentMethod = ReadNullableEnum<PaymentMethod>(document, "paymentMethod"),
            CompletedByUserId = ReadNullableObjectIdString(document, "completedByUserId"),
            CancelledByUserId = ReadNullableObjectIdString(document, "cancelledByUserId"),
            CreatedAt = ReadDateTime(document, "createdAt"),
            UpdatedAt = ReadDateTime(document, "updatedAt")
        };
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

    private static BsonDocument? ReadSubDocument(BsonDocument document, string field) =>
        document.TryGetValue(field, out var value) && value is BsonDocument subDocument
            ? subDocument
            : null;

    private static string ReadObjectIdString(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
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

    private static string? ReadNullableObjectIdString(BsonDocument document, string field)
    {
        var value = ReadObjectIdString(document, field);
        return value.Length == 0 ? null : value;
    }

    private static DateOnly ReadDate(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return default;
        }

        if (value.BsonType == BsonType.DateTime)
        {
            return DateOnly.FromDateTime(value.ToUniversalTime());
        }

        if (value.BsonType != BsonType.String)
        {
            return default;
        }

        return DateOnly.TryParseExact(
            value.AsString,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : default;
    }

    private static TimeOnly ReadTime(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return default;
        }

        return MongoAvailabilityRepository.ReadTime(value) ?? default;
    }

    private static DateTime ReadDateTime(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || value.IsBsonNull)
        {
            return default;
        }

        return value.BsonType == BsonType.DateTime ? value.ToUniversalTime() : default;
    }

    private static TEnum ReadEnum<TEnum>(BsonDocument document, string field, TEnum fallback)
        where TEnum : struct, Enum
    {
        var raw = ReadString(document, field);
        return Enum.TryParse<TEnum>(raw, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : fallback;
    }

    private static TEnum? ReadNullableEnum<TEnum>(BsonDocument document, string field)
        where TEnum : struct, Enum
    {
        var raw = ReadString(document, field);
        return Enum.TryParse<TEnum>(raw, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;
    }
}
