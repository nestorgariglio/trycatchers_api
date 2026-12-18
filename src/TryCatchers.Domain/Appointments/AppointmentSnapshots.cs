namespace TryCatchers.Domain.Appointments;

public sealed record AppointmentServiceSnapshot(
    string Id,
    string Name,
    int DurationMinutes,
    decimal Price);

public sealed record AppointmentProfessionalSnapshot(string Id, string Name);

public sealed record AppointmentClientSnapshot(string? UserId, string Name, string Phone);
