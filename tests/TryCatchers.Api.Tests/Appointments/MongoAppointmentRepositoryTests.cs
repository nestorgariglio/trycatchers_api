using System.Reflection;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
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

    [Fact]
    public void MapToAppointment_RoundTripsPersistedDocument()
    {
        var serviceId = ObjectId.GenerateNewId();
        var professionalId = ObjectId.GenerateNewId();
        var clientId = ObjectId.GenerateNewId();
        var staffId = ObjectId.GenerateNewId();
        var createdAt = new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);
        var updatedAt = new DateTime(2026, 12, 17, 14, 30, 0, DateTimeKind.Utc);

        var source = new Appointment
        {
            Date = new DateOnly(2026, 12, 18),
            StartTime = new TimeOnly(9, 5),
            EndTime = new TimeOnly(9, 35),
            Service = new AppointmentServiceSnapshot(serviceId.ToString(), "Corte", 30, 5000.50m),
            Professional = new AppointmentProfessionalSnapshot(professionalId.ToString(), "Lucas"),
            Client = new AppointmentClientSnapshot(clientId.ToString(), "Ana", "3794111222"),
            Source = AppointmentSource.Web,
            CreatedByUserId = clientId.ToString(),
            Status = AppointmentStatus.Completed,
            PaymentMethod = PaymentMethod.MercadoPago,
            CompletedByUserId = staffId.ToString(),
            CancelledByUserId = null,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

        var document = MongoAppointmentRepository.MapToDocument(source);
        var mapped = MongoAppointmentRepository.MapToAppointment(document);

        Assert.Equal(document["_id"].AsObjectId.ToString(), mapped.Id);
        Assert.Equal(new DateOnly(2026, 12, 18), mapped.Date);
        Assert.Equal(new TimeOnly(9, 5), mapped.StartTime);
        Assert.Equal(new TimeOnly(9, 35), mapped.EndTime);
        Assert.Equal(serviceId.ToString(), mapped.Service.Id);
        Assert.Equal("Corte", mapped.Service.Name);
        Assert.Equal(30, mapped.Service.DurationMinutes);
        Assert.Equal(5000.50m, mapped.Service.Price);
        Assert.Equal(professionalId.ToString(), mapped.Professional.Id);
        Assert.Equal("Lucas", mapped.Professional.Name);
        Assert.Equal(clientId.ToString(), mapped.Client.UserId);
        Assert.Equal("Ana", mapped.Client.Name);
        Assert.Equal("3794111222", mapped.Client.Phone);
        Assert.Equal(AppointmentSource.Web, mapped.Source);
        Assert.Equal(clientId.ToString(), mapped.CreatedByUserId);
        Assert.Equal(AppointmentStatus.Completed, mapped.Status);
        Assert.Equal(PaymentMethod.MercadoPago, mapped.PaymentMethod);
        Assert.Equal(staffId.ToString(), mapped.CompletedByUserId);
        Assert.Null(mapped.CancelledByUserId);
        Assert.Equal(createdAt, mapped.CreatedAt);
        Assert.Equal(updatedAt, mapped.UpdatedAt);
    }

    [Fact]
    public void MapToAppointment_WithMissingOrNullFields_ReturnsSafeDefaults()
    {
        var mapped = MongoAppointmentRepository.MapToAppointment(new BsonDocument
        {
            { "_id", BsonNull.Value },
            { "date", BsonNull.Value },
            { "startTime", BsonNull.Value },
            { "client", new BsonDocument { { "userId", BsonNull.Value } } },
            { "paymentMethod", BsonNull.Value },
            { "status", "NotAStatus" }
        });

        Assert.Equal(string.Empty, mapped.Id);
        Assert.Equal(default, mapped.Date);
        Assert.Equal(default, mapped.StartTime);
        Assert.Null(mapped.Client.UserId);
        Assert.Null(mapped.PaymentMethod);
        Assert.Null(mapped.CompletedByUserId);
        Assert.Null(mapped.CancelledByUserId);
        Assert.Equal(AppointmentStatus.Pending, mapped.Status);
        Assert.Equal(AppointmentSource.Web, mapped.Source);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMappedAppointment_AndShortCircuitsInvalidIds()
    {
        var state = new RecordingState();
        var repository = new MongoAppointmentRepository(
            ProxyDatabase.Create(state),
            new StubAvailabilityRepository());

        Assert.Null(await repository.GetByIdAsync("not-an-object-id"));
        Assert.Equal(0, state.CollectionOperations);

        var id = ObjectId.GenerateNewId();
        state.NextFindResult = new BsonDocument
        {
            { "_id", id },
            { "date", "2026-12-18" },
            { "startTime", "09:00" },
            { "endTime", "09:30" },
            { "status", "Pending" },
            { "source", "Web" }
        };

        var found = await repository.GetByIdAsync(id.ToString());

        Assert.NotNull(found);
        Assert.Equal(id.ToString(), found.Id);
        Assert.Equal(new DateOnly(2026, 12, 18), found.Date);
        Assert.Equal(new TimeOnly(9, 0), found.StartTime);
        Assert.Equal(new TimeOnly(9, 30), found.EndTime);
        Assert.Equal(new BsonDocument("_id", id), state.LastRenderedFilter);
    }

    [Fact]
    public async Task TryTransitionAsync_CompletesOnlyPending_AndSetsPaymentAndAuditFields()
    {
        var state = new RecordingState();
        var repository = new MongoAppointmentRepository(
            ProxyDatabase.Create(state),
            new StubAvailabilityRepository());

        var id = ObjectId.GenerateNewId();
        var staffId = ObjectId.GenerateNewId();
        var updatedAt = new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);
        state.NextFindOneAndUpdateResult = new BsonDocument("_id", id);

        var transitioned = await repository.TryTransitionAsync(
            id.ToString(),
            AppointmentStatus.Pending,
            AppointmentStatus.Completed,
            PaymentMethod.Efectivo,
            staffId.ToString(),
            cancelledByUserId: null,
            updatedAt);

        Assert.True(transitioned);
        Assert.Equal(
            new BsonDocument { { "_id", id }, { "status", "Pending" } },
            state.LastRenderedFilter);

        var set = state.LastRenderedUpdate!["$set"].AsBsonDocument;
        Assert.Equal("Completed", set["status"].AsString);
        Assert.Equal("Efectivo", set["paymentMethod"].AsString);
        Assert.Equal(staffId, set["completedByUserId"].AsObjectId);
        Assert.Equal(updatedAt, set["updatedAt"].ToUniversalTime());
        Assert.False(set.Contains("cancelledByUserId"));
    }

    [Fact]
    public async Task TryTransitionAsync_WhenNoAppointmentIsStillPending_ReturnsFalse()
    {
        var state = new RecordingState();
        var repository = new MongoAppointmentRepository(
            ProxyDatabase.Create(state),
            new StubAvailabilityRepository());

        var id = ObjectId.GenerateNewId();
        var userId = ObjectId.GenerateNewId();
        state.NextFindOneAndUpdateResult = null;

        var transitioned = await repository.TryTransitionAsync(
            id.ToString(),
            AppointmentStatus.Pending,
            AppointmentStatus.Cancelled,
            paymentMethod: null,
            completedByUserId: null,
            cancelledByUserId: userId.ToString(),
            new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc));

        Assert.False(transitioned);
        var set = state.LastRenderedUpdate!["$set"].AsBsonDocument;
        Assert.Equal("Cancelled", set["status"].AsString);
        Assert.Equal(userId, set["cancelledByUserId"].AsObjectId);
        Assert.False(set.Contains("paymentMethod"));
        Assert.False(set.Contains("completedByUserId"));
    }

    [Fact]
    public async Task TryTransitionAsync_WithInvalidId_ReturnsFalseWithoutTouchingCollections()
    {
        var state = new RecordingState();
        var repository = new MongoAppointmentRepository(
            ProxyDatabase.Create(state),
            new StubAvailabilityRepository());

        var transitioned = await repository.TryTransitionAsync(
            "not-an-object-id",
            AppointmentStatus.Pending,
            AppointmentStatus.Completed,
            PaymentMethod.Efectivo,
            ObjectId.GenerateNewId().ToString(),
            cancelledByUserId: null,
            DateTime.UtcNow);

        Assert.False(transitioned);
        Assert.Equal(0, state.CollectionOperations);
    }

    private sealed class RecordingState
    {
        public BsonDocument? LastInserted { get; set; }
        public BsonDocument? NextFindResult { get; set; }
        public BsonDocument? NextFindOneAndUpdateResult { get; set; }
        public BsonDocument? LastRenderedFilter { get; set; }
        public BsonDocument? LastRenderedUpdate { get; set; }
        public int CollectionOperations { get; set; }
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
            _state.CollectionOperations++;
            var serializer = BsonSerializer.LookupSerializer<BsonDocument>();
            var registry = BsonSerializer.SerializerRegistry;

            switch (targetMethod?.Name)
            {
                case nameof(IMongoCollection<BsonDocument>.InsertOneAsync):
                {
                    _state.LastInserted = (BsonDocument)args![0]!;
                    return Task.CompletedTask;
                }
                case nameof(IMongoCollection<BsonDocument>.FindAsync):
                {
                    var filter = (FilterDefinition<BsonDocument>)args![0]!;
                    _state.LastRenderedFilter = filter.Render(new RenderArgs<BsonDocument>(serializer, registry));
                    var cursor = CursorProxy.Create(_state.NextFindResult);
                    return Task.FromResult(cursor);
                }
                case nameof(IMongoCollection<BsonDocument>.FindOneAndUpdateAsync):
                {
                    var filter = (FilterDefinition<BsonDocument>)args![0]!;
                    var update = (UpdateDefinition<BsonDocument>)args[1]!;
                    _state.LastRenderedFilter = filter.Render(new RenderArgs<BsonDocument>(serializer, registry));
                    _state.LastRenderedUpdate = update.Render(new RenderArgs<BsonDocument>(serializer, registry)).AsBsonDocument;
                    return Task.FromResult(_state.NextFindOneAndUpdateResult!);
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
        private BsonDocument? _item;
        private bool _delivered;

        public static IAsyncCursor<BsonDocument> Create(BsonDocument? item)
        {
            var proxy = Create<IAsyncCursor<BsonDocument>, CursorProxy>();
            ((CursorProxy)(object)proxy)._item = item;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case nameof(IAsyncCursor<BsonDocument>.MoveNextAsync):
                    return Task.FromResult(MoveNextCore());
                case nameof(IAsyncCursor<BsonDocument>.MoveNext):
                    return MoveNextCore();
                case "get_Current":
                    return _item is null
                        ? Enumerable.Empty<BsonDocument>()
                        : new[] { _item };
                case nameof(IDisposable.Dispose):
                    return null;
                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }

        private bool MoveNextCore()
        {
            if (_delivered || _item is null)
            {
                return false;
            }

            _delivered = true;
            return true;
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
