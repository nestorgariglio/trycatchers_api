namespace TryCatchers.Application.Availability.DTOs;

public sealed record AvailabilityResponse(
    string Date,
    string ProfessionalId,
    string ServiceId,
    int DurationMinutes,
    IReadOnlyList<string> AvailableSlots);
