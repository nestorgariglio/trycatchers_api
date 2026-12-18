using System.ComponentModel.DataAnnotations;

namespace TryCatchers.Application.Appointments.DTOs;

public class CreateAppointmentRequest
{
    [Required(ErrorMessage = "professionalId is required.")]
    public string ProfessionalId { get; init; } = string.Empty;

    [Required(ErrorMessage = "serviceId is required.")]
    public string ServiceId { get; init; } = string.Empty;

    [Required(ErrorMessage = "date is required.")]
    public string Date { get; init; } = string.Empty;

    [Required(ErrorMessage = "startTime is required.")]
    public string StartTime { get; init; } = string.Empty;
}

public sealed class CreateStaffAppointmentRequest : CreateAppointmentRequest
{
    [Required(ErrorMessage = "clientName is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "clientName must be between 2 and 100 characters.")]
    public string ClientName { get; init; } = string.Empty;

    [Required(ErrorMessage = "clientPhone is required.")]
    [StringLength(30, MinimumLength = 6, ErrorMessage = "clientPhone must be between 6 and 30 characters.")]
    public string ClientPhone { get; init; } = string.Empty;
}

public class CompleteAppointmentRequest
{
    [Required(ErrorMessage = "paymentMethod is required.")]
    public string PaymentMethod { get; init; } = string.Empty;
}
