namespace TryCatchers.Application.BusinessSettings.DTOs;

public sealed class BusinessSettingsResponse
{
    public string BusinessName { get; set; } = string.Empty;
    public string Timezone { get; set; } = string.Empty;
    public int MinCancellationHours { get; set; }
    public List<BusinessDayScheduleResponse> Schedule { get; set; } = [];
}

public sealed class BusinessDayScheduleResponse
{
    public int DayOfWeek { get; set; }
    public bool IsOpen { get; set; }
    public List<BusinessShiftResponse> Shifts { get; set; } = [];
}

public sealed class BusinessShiftResponse
{
    public string OpenTime { get; set; } = string.Empty;
    public string CloseTime { get; set; } = string.Empty;
}

public sealed class UpdateBusinessSettingsRequest
{
    public string BusinessName { get; set; } = string.Empty;
    public string Timezone { get; set; } = string.Empty;
    public int MinCancellationHours { get; set; }
    public List<BusinessDayScheduleRequest> Schedule { get; set; } = [];
}

public sealed class BusinessDayScheduleRequest
{
    public int DayOfWeek { get; set; }
    public bool IsOpen { get; set; }
    public List<BusinessShiftRequest> Shifts { get; set; } = [];
}

public sealed class BusinessShiftRequest
{
    public string OpenTime { get; set; } = string.Empty;
    public string CloseTime { get; set; } = string.Empty;
}
