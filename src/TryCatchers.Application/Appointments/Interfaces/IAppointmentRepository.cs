using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Application.Appointments.Interfaces;

public interface IAppointmentRepository
{
    Task<AppointmentProfessionalInfo?> GetProfessionalAsync(
        string professionalId, CancellationToken cancellationToken = default);

    Task<AppointmentServiceInfo?> GetServiceAsync(
        string serviceId, CancellationToken cancellationToken = default);

    Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId, DateOnly date, CancellationToken cancellationToken = default);

    Task<Appointment> CreateAsync(
        Appointment appointment, CancellationToken cancellationToken = default);

    Task<Appointment?> GetByIdAsync(
        string appointmentId, CancellationToken cancellationToken = default);

    Task<bool> TryTransitionAsync(
        string appointmentId,
        AppointmentStatus expectedStatus,
        AppointmentStatus newStatus,
        PaymentMethod? paymentMethod,
        string? completedByUserId,
        string? cancelledByUserId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default);
}
