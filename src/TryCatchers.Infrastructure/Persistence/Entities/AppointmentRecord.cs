using TryCatchers.Domain.Appointments;

namespace TryCatchers.Infrastructure.Persistence.Entities;

public sealed class AppointmentRecord
{
    public string Id { get; set; } = IdGenerator.NewId();

    public string ServiceId { get; set; } = string.Empty;

    public string ServiceName { get; set; } = string.Empty;

    public decimal ServicePrice { get; set; }

    public int ServiceDurationMinutes { get; set; }

    public string ProfessionalId { get; set; } = string.Empty;

    public string ProfessionalName { get; set; } = string.Empty;

    public string? ClientUserId { get; set; }

    public string ClientName { get; set; } = string.Empty;

    public string ClientPhone { get; set; } = string.Empty;

    public string? ClientEmail { get; set; }

    public string CreatedByUserId { get; set; } = string.Empty;

    public AppointmentSource Source { get; set; }

    public DateOnly Date { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    public PaymentMethod? PaymentMethod { get; set; }

    public string? CompletedByUserId { get; set; }

    public string? CancelledByUserId { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ServiceRecord Service { get; set; } = null!;

    public ProfessionalRecord Professional { get; set; } = null!;

    public ApplicationUser? ClientUser { get; set; }

    public ApplicationUser CreatedByUser { get; set; } = null!;
}
