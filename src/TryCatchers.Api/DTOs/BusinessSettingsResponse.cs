namespace TryCatchers.Api.DTOs
{

    public class BusinessSettingsResponse
    {
        public string BusinessName { get; set; } = string.Empty;

        public string Timezone { get; set; } = string.Empty;

        public int MinCancellationHours { get; set; }

        public List<BusinessDayScheduleResponse> Schedule { get; set; } = [];
    }

    public class BusinessDayScheduleResponse
    {
        public int DayOfWeek { get; set; }

        public bool IsOpen { get; set; }

        public List<BusinessShiftResponse> Shifts { get; set; } = [];
    }

    public class BusinessShiftResponse
    {
        public string OpenTime { get; set; } = string.Empty;

        public string CloseTime { get; set; } = string.Empty;
    }
}
