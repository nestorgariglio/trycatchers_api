using System.Reflection;
using MongoDB.Bson;
using MongoDB.Driver;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Api.Tests.Availability;

public class MongoAvailabilityRepositoryTests
{
    [Fact]
    public void MapBusinessSettings_ParsesScheduleAndShifts_AndSkipsInvalidShifts()
    {
        var document = new BsonDocument
        {
            { "timezone", "America/Argentina/Buenos_Aires" },
            { "minCancellationHours", 24 },
            {
                "schedule", new BsonArray
                {
                    new BsonDocument
                    {
                        { "dayOfWeek", 1 },
                        { "isOpen", true },
                        {
                            "shifts", new BsonArray
                            {
                                new BsonDocument { { "openTime", "09:00" }, { "closeTime", "13:00" } },
                                new BsonDocument { { "openTime", "16:00" }, { "closeTime", "20:00" } }
                            }
                        }
                    },
                    new BsonDocument
                    {
                        { "dayOfWeek", 2 },
                        { "isOpen", true },
                        {
                            "shifts", new BsonArray
                            {
                                new BsonDocument { { "openTime", "18:00" }, { "closeTime", "09:00" } },
                                new BsonDocument { { "openTime", "10:00" }, { "closeTime", "10:00" } },
                                new BsonDocument { { "openTime", "not-a-time" }, { "closeTime", "12:00" } }
                            }
                        }
                    },
                    new BsonDocument
                    {
                        { "dayOfWeek", 0 },
                        { "isOpen", false },
                        { "shifts", new BsonArray() }
                    }
                }
            }
        };

        var settings = MongoAvailabilityRepository.MapBusinessSettings(document);

        Assert.Equal("America/Argentina/Buenos_Aires", settings.Timezone);
        Assert.Equal(24, settings.MinCancellationHours);
        Assert.Equal(3, settings.Schedule.Count);

        var monday = settings.Schedule[0];
        Assert.Equal(1, monday.DayOfWeek);
        Assert.True(monday.IsOpen);
        Assert.Equal(2, monday.Shifts.Count);
        Assert.Equal(new TimeOnly(9, 0), monday.Shifts[0].Start);
        Assert.Equal(new TimeOnly(13, 0), monday.Shifts[0].End);
        Assert.Equal(new TimeOnly(16, 0), monday.Shifts[1].Start);
        Assert.Equal(new TimeOnly(20, 0), monday.Shifts[1].End);

        var tuesday = settings.Schedule[1];
        Assert.Equal(2, tuesday.DayOfWeek);
        Assert.Empty(tuesday.Shifts);

        var sunday = settings.Schedule[2];
        Assert.Equal(0, sunday.DayOfWeek);
        Assert.False(sunday.IsOpen);
        Assert.Empty(sunday.Shifts);
    }

    [Fact]
    public void ReadTime_ParsesStringsAndMinutes_AndRejectsInvalidValues()
    {
        Assert.Equal(new TimeOnly(9, 30), MongoAvailabilityRepository.ReadTime(new BsonString("09:30")));
        Assert.Equal(new TimeOnly(9, 5), MongoAvailabilityRepository.ReadTime(new BsonInt32(545)));
        Assert.Equal(new TimeOnly(23, 59), MongoAvailabilityRepository.ReadTime(new BsonInt64(1439)));

        Assert.Null(MongoAvailabilityRepository.ReadTime(new BsonString("9:00")));
        Assert.Null(MongoAvailabilityRepository.ReadTime(new BsonString("25:00")));
        Assert.Null(MongoAvailabilityRepository.ReadTime(new BsonInt32(1440)));
        Assert.Null(MongoAvailabilityRepository.ReadTime(new BsonInt32(-1)));
        Assert.Null(MongoAvailabilityRepository.ReadTime(BsonNull.Value));
        Assert.Null(MongoAvailabilityRepository.ReadTime((BsonValue?)null));
    }

    [Fact]
    public async Task Repository_ShortCircuitsInvalidIds_WithoutTouchingCollections()
    {
        var state = new RecordingState();
        var repository = new MongoAvailabilityRepository(ProxyDatabase.Create(state));

        Assert.Equal(4, state.CollectionLookups);

        Assert.Null(await repository.GetProfessionalAsync("not-an-object-id"));
        Assert.Null(await repository.GetServiceAsync("not-an-object-id"));
        Assert.Empty(await repository.GetBusyIntervalsAsync("not-an-object-id", new DateOnly(2026, 12, 18)));
        Assert.Equal(0, state.CollectionOperations);
    }

    private sealed class RecordingState
    {
        public int CollectionLookups { get; set; }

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
                _state.CollectionLookups++;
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
            throw new NotSupportedException(targetMethod?.Name);
        }
    }
}
