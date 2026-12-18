namespace TryCatchers.Domain.Settings;

public class BusinessSettings
{
    public string Id { get; set; } = string.Empty;

    public string BusinessName { get; set; } = string.Empty;

    public string Timezone { get; set; } = string.Empty;

    public int MinCancellationHours { get; set; }

    public List<BusinessDaySchedule> Schedule { get; set; } = [];
}

public class BusinessDaySchedule
{
    public int DayOfWeek { get; set; }

    public bool IsOpen { get; set; }

    public List<BusinessShift> Shifts { get; set; } = [];
}

public class BusinessShift
{
    public string OpenTime { get; set; } = string.Empty;

    public string CloseTime { get; set; } = string.Empty;
}
