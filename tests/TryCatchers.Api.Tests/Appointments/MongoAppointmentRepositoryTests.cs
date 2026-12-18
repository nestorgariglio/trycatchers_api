using System.Reflection;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Api.Tests.Appointments;

public class MongoAppointmentRepositoryTests
{
    [Fact]
    public async Task CreateAsync_PersistsSnapshotsAndReturnsGeneratedId()
    {
        var state = new RecordingState();
        var repository = new MongoAppointmentRepository(
            ProxyDatabase.Create(state),
            new StubAvailabilityRepository());

        var serviceId = ObjectId.GenerateNewId().ToString();
        var professionalId = ObjectId.GenerateNewId().ToString();
        var clientUserId = ObjectId.GenerateNewId().ToString();
        var createdAt = new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);

        var appointment = new Appointment
        {
            Date = new DateOnly(2026, 12, 18),
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(9, 30),
            Service = new AppointmentServiceSnapshot(serviceId, "Corte", 30, 5000m),
            Professional = new AppointmentProfessionalSnapshot(professionalId, "Lucas"),
            Client = new AppointmentClientSnapshot(clientUserId, "Ana", "3794111222"),
            Source = AppointmentSource.Web,
            CreatedByUserId = clientUserId,
            Status = AppointmentStatus.Pending,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

        var created = await repository.CreateAsync(appointment);

        Assert.True(ObjectId.TryParse(created.Id, out _));

        var document = state.LastInserted!;
        Assert.Equal(created.Id, document["_id"].AsObjectId.ToString());
        Assert.Equal("2026-12-18", document["date"].AsString);
        Assert.Equal("09:00", document["startTime"].AsString);
        Assert.Equal("09:30", document["endTime"].AsString);

        var service = document["service"].AsBsonDocument;
        Assert.Equal(serviceId, service["id"].AsObjectId.ToString());
        Assert.Equal("Corte", service["name"].AsString);
        Assert.Equal(30, service["durationMinutes"].AsInt32);
        Assert.Equal(BsonType.Decimal128, service["price"].BsonType);
        Assert.Equal(5000m, Decimal128.ToDecimal(service["price"].AsDecimal128));

        var professional = document["professional"].AsBsonDocument;
        Assert.Equal(professionalId, professional["id"].AsObjectId.ToString());
        Assert.Equal("Lucas", professional["name"].AsString);

        var client = document["client"].AsBsonDocument;
        Assert.Equal(clientUserId, client["userId"].AsObjectId.ToString());
        Assert.Equal("Ana", client["name"].AsString);
        Assert.Equal("3794111222", client["phone"].AsString);

        Assert.Equal("Web", document["source"].AsString);
        Assert.Equal("Pending", document["status"].AsString);
        Assert.True(document["paymentMethod"].IsBsonNull);
        Assert.True(document["completedByUserId"].IsBsonNull);
        Assert.True(document["cancelledByUserId"].IsBsonNull);
        Assert.Equal(createdAt, document["createdAt"].ToUniversalTime());
        Assert.Equal(createdAt, document["updatedAt"].ToUniversalTime());
    }

    [Fact]
    public async Task CreateAsync_WhenStaffAppointment_PersistsNullClientUserId()
    {
        var state = new RecordingState();
        var repository = new MongoAppointmentRepository(
            ProxyDatabase.Create(state),
            new StubAvailabilityRepository());

        var appointment = new Appointment
        {
            Date = new DateOnly(2026, 12, 18),
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(9, 30),
            Service = new AppointmentServiceSnapshot(
                ObjectId.GenerateNewId().ToString(),
                "Corte",
                30,
                5000m),
            Professional = new AppointmentProfessionalSnapshot(
                ObjectId.GenerateNewId().ToString(),
                "Lucas"),
            Client = new AppointmentClientSnapshot(null, "Juan", "3794555666"),
            Source = AppointmentSource.Staff,
            CreatedByUserId = ObjectId.GenerateNewId().ToString(),
            Status = AppointmentStatus.Pending
        };

        await repository.CreateAsync(appointment);

        var document = state.LastInserted!;
        Assert.True(document["client"].AsBsonDocument["userId"].IsBsonNull);
        Assert.Equal("Staff", document["source"].AsString);
        Assert.Equal("Juan", document["client"].AsBsonDocument["name"].AsString);
    }

    private sealed class RecordingState
    {
        public BsonDocument? LastInserted { get; set; }
    }

    private class ProxyDatabase : DispatchProxy
    {
        private RecordingState _state = null!;
        private IMongoCollection<BsonDocument> _collection = null!;

        public static IMongoDatabase Create(RecordingState state)
        {
            var proxy = Create<IMongoDatabase, ProxyDatabase>();
            var typed = (ProxyDatabase)(object)proxy;
            typed._state = state;
            typed._collection = ProxyCollection.Create(state);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IMongoDatabase.GetCollection))
            {
                return _collection;
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private class ProxyCollection : DispatchProxy
    {
        private RecordingState _state = null!;

        public static IMongoCollection<BsonDocument> Create(RecordingState state)
        {
            var proxy = Create<IMongoCollection<BsonDocument>, ProxyCollection>();
            ((ProxyCollection)(object)proxy)._state = state;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IMongoCollection<BsonDocument>.InsertOneAsync))
            {
                _state.LastInserted = (BsonDocument)args![0]!;
                return Task.CompletedTask;
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private sealed class StubAvailabilityRepository : IAvailabilityRepository
    {
        public Task<ProfessionalAvailability?> GetProfessionalAsync(
            string professionalId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ProfessionalAvailability?>(null);

        public Task<ServiceAvailability?> GetServiceAsync(
            string serviceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ServiceAvailability?>(null);

        public Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<BusinessScheduleInfo?>(null);

        public Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
            string professionalId,
            DateOnly date,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeRange>>([]);
    }
}
