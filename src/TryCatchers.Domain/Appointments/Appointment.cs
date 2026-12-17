using System;
using System.Collections.Generic;
using System.Text;

using static TryCatchers.Domain.Appointments.AppointmentSnapshots;

namespace TryCatchers.Domain.Appointments;

public sealed class Appointment
{

    public string Id { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; } 
    public TimeOnly EndTime { get; set; }
    public AppointmentServiceSnapshot Service { get; set; } = new(string.Empty, string.Empty, 0, 0m);
    public AppointmentProfesionalSnapshot Profesional { get; set; } = new(string.Empty, string.Empty);
    public AppointmentClientSnapshot Client { get; set; } = new(null, string.Empty, string.Empty);
    public AppointmentSource Source { get; set; } = AppointmentSource.Web;
    public string CreatedByUserId { get; set; } = string.Empty;
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;
    public PaymentMethod? PaymentMethod { get; set; }
    public string? CompletedByUserId { get; set; }
    public string? CancelledByUserId { get; set; }
    public DateTime CreateAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdateAt { get; set; } = DateTime.UtcNow;




}
