using MongoDB.Bson;

namespace TryCatchers.Api.Infrastructure.Seeding;

/// <summary>
/// Default values for the singleton <c>business_settings</c> document required by the ERS.
/// They are editable later from the Admin panel, so they only need to be a sensible starting point.
/// </summary>
public static class BusinessSettingsDefaults
{
    public const string BusinessName = "TryCatchers";

    public const string Timezone = "America/Argentina/Buenos_Aires";

    public const int MinCancellationHours = 0;

    /// <summary>
    /// Fixed identifier for the singleton document. It makes the seed idempotent even when two
    /// instances start at the same time: the second insert fails on the duplicate <c>_id</c>.
    /// </summary>
    public static readonly ObjectId SingletonId = ObjectId.Parse("000000000000000000000001");

    public static BsonDocument CreateDocument()
    {
        var schedule = new BsonArray();

        for (var day = 0; day <= 6; day++)
        {
            // dayOfWeek: 0 Sunday .. 6 Saturday. Default: open Monday to Saturday, closed on Sunday.
            var isOpen = day != 0;
            var shifts = new BsonArray();

            if (isOpen)
            {
                shifts.Add(new BsonDocument
                {
                    { "openTime", "09:00" },
                    { "closeTime", "18:00" }
                });
            }

            schedule.Add(new BsonDocument
            {
                { "dayOfWeek", day },
                { "isOpen", isOpen },
                { "shifts", shifts }
            });
        }

        return new BsonDocument
        {
            { "_id", SingletonId },
            { "businessName", BusinessName },
            { "timezone", Timezone },
            { "minCancellationHours", MinCancellationHours },
            { "schedule", schedule }
        };
    }
}
