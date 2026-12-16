
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace TryCatchers.Api.Domain;

[BsonIgnoreExtraElements]
public class BusinessSettings
{
    [BsonId]
    public ObjectId Id { get; set; }

    [BsonElement("businessName")]
    public string BusinessName { get; set; } = string.Empty;

    [BsonElement("timezone")]
    public string Timezone { get; set; } = string.Empty;

    [BsonElement("minCancellationHours")]
    public int MinCancellationHours { get; set; }

    [BsonElement("schedule")]
    public List<BusinessDaySchedule> Schedule { get; set; } = [];
}

public class BusinessDaySchedule
{
    [BsonElement("dayOfWeek")]
    public int DayOfWeek { get; set; }

    [BsonElement("isOpen")]
    public bool IsOpen { get; set; }

    [BsonElement("shifts")]
    public List<BusinessShift> Shifts { get; set; } = [];
}

public class BusinessShift
{
    [BsonElement("openTime")]
    public string OpenTime { get; set; } = string.Empty;

    [BsonElement("closeTime")]
    public string CloseTime { get; set; } = string.Empty;
}