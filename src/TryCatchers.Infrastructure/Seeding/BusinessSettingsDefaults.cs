using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Infrastructure.Seeding;

/// <summary>
/// Default values for the singleton <c>business_settings</c> row required by the ERS.
/// </summary>
public static class BusinessSettingsDefaults
{
    public const string SingletonId = "000000000000000000000001";

    public const string BusinessName = "TryCatchers";

    public const string Timezone = "America/Argentina/Buenos_Aires";

    public const int MinCancellationHours = 0;

    public static BusinessSettingsRecord CreateEntity()
    {
        var schedule = new List<BusinessDayScheduleRecord>(7);

        for (var day = 0; day <= 6; day++)
        {
            var isOpen = day != 0;
            var daySchedule = new BusinessDayScheduleRecord
            {
                BusinessSettingsId = SingletonId,
                DayOfWeek = day,
                IsOpen = isOpen,
                Shifts = isOpen
                    ?
                    [
                        new BusinessShiftRecord
                        {
                            OpenTime = new TimeOnly(9, 0),
                            CloseTime = new TimeOnly(18, 0)
                        }
                    ]
                    : []
            };

            schedule.Add(daySchedule);
        }

        return new BusinessSettingsRecord
        {
            Id = SingletonId,
            BusinessName = BusinessName,
            Timezone = Timezone,
            MinCancellationHours = MinCancellationHours,
            Schedule = schedule
        };
    }
}
