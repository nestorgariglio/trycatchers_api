namespace TryCatchers.Application.Appointments.DTOs;

public sealed record AppointmentResponse(
    string Id,
    string Date,
    string StartTime,
    string EndTime,
    AppointmentServiceResponse Service,
    AppointmentProfessionalResponse Professional,
    AppointmentClientResponse Client,
    string Source,
    string CreatedByUserId,
    string Status,
    string? PaymentMethod,
    string? CompletedByUserId,
    string? CancelledByUserId,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record AppointmentServiceResponse(
    string Id,
    string Name,
    int DurationMinutes,
    decimal Price);

public sealed record AppointmentProfessionalResponse(string Id, string Name);

public sealed record AppointmentClientResponse(string? UserId, string Name, string Phone);
