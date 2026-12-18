namespace TryCatchers.Infrastructure.Persistence.Entities;

public sealed class BusinessSettingsRecord
{
    public string Id { get; set; } = string.Empty;

    public string BusinessName { get; set; } = string.Empty;

    public string Timezone { get; set; } = string.Empty;

    public int MinCancellationHours { get; set; }

    public List<BusinessDayScheduleRecord> Schedule { get; set; } = [];
}

public sealed class BusinessDayScheduleRecord
{
    public int Id { get; set; }

    public string BusinessSettingsId { get; set; } = string.Empty;

    public int DayOfWeek { get; set; }

    public bool IsOpen { get; set; }

    public BusinessSettingsRecord BusinessSettings { get; set; } = null!;

    public List<BusinessShiftRecord> Shifts { get; set; } = [];
}

public sealed class BusinessShiftRecord
{
    public int Id { get; set; }

    public int BusinessDayScheduleId { get; set; }

    public TimeOnly OpenTime { get; set; }

    public TimeOnly CloseTime { get; set; }

    public BusinessDayScheduleRecord DaySchedule { get; set; } = null!;
}
