using TryCatchers.Domain.Appointments;

namespace TryCatchers.Application.Availability.DTOs;

public sealed record ProfessionalAvailability(string Id, bool IsActive);

public sealed record ServiceAvailability(string Id, int DurationMinutes, bool IsActive);

public sealed record BusinessScheduleDay(int DayOfWeek, bool IsOpen, IReadOnlyList<TimeRange> Shifts);

public sealed record BusinessScheduleInfo(
    string Timezone,
    IReadOnlyList<BusinessScheduleDay> Schedule,
    int MinCancellationHours = 0);
