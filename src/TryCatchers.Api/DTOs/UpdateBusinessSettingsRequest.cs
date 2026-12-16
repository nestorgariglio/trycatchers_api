namespace TryCatchers.Api.DTOs
{
    public class UpdateBusinessSettingsRequest
    {
        public string BusinessName { get; set; } = string.Empty;

        public string Timezone { get; set; } = string.Empty;

        public int MinCancellationHours { get; set; }

        public List<BusinessDayScheduleRequest> Schedule { get; set; } = [];
    }

    public class BusinessDayScheduleRequest
    {
        public int DayOfWeek { get; set; }

        public bool IsOpen { get; set; }

        public List<BusinessShiftRequest> Shifts { get; set; } = [];
    }

    public class BusinessShiftRequest
    {
        public string OpenTime { get; set; } = string.Empty;

        public string CloseTime { get; set; } = string.Empty;
    }
}
