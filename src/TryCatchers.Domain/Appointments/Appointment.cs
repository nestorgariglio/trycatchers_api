namespace TryCatchers.Domain.Appointments;

/// <summary>
/// A booked appointment persisted in the <c>appointments</c> collection. Service, professional
/// and client data are frozen at booking time as an immutable historical snapshot (RN-05/RN-15).
/// </summary>
public sealed class Appointment
{
    public string Id { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public AppointmentServiceSnapshot Service { get; set; } = new(string.Empty, string.Empty, 0, 0m);
    public AppointmentProfessionalSnapshot Professional { get; set; } = new(string.Empty, string.Empty);
    public AppointmentClientSnapshot Client { get; set; } = new(null, string.Empty, string.Empty);
    public AppointmentSource Source { get; set; } = AppointmentSource.Web;
    public string CreatedByUserId { get; set; } = string.Empty;
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;
    public PaymentMethod? PaymentMethod { get; set; }
    public string? CompletedByUserId { get; set; }
    public string? CancelledByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
