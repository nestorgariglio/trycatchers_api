namespace TryCatchers.Application.Appointments.DTOs;

public sealed record AppointmentProfessionalInfo(string Id, string Name, bool IsActive);

public sealed record AppointmentServiceInfo(
    string Id,
    string Name,
    int DurationMinutes,
    decimal Price,
    bool IsActive);
