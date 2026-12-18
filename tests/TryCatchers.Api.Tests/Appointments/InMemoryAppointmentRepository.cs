using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Api.Tests.Appointments;

internal sealed class InMemoryAppointmentRepository : IAppointmentRepository
{
    public AppointmentProfessionalInfo? Professional { get; set; } = new("pro", "Lucas", true);

    public AppointmentServiceInfo? Service { get; set; } = new("svc", "Corte", 30, 5000m, true);

    public BusinessScheduleInfo? BusinessSettings { get; set; }

    public List<TimeRange> BusyIntervals { get; } = [];

    public List<Appointment> Created { get; } = [];

    public List<Appointment> Existing { get; } = [];

    public int BusyQueryCount { get; private set; }

    public Task<AppointmentProfessionalInfo?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Professional);

    public Task<AppointmentServiceInfo?> GetServiceAsync(
        string serviceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Service);

    public Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(BusinessSettings);

    public Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        BusyQueryCount++;
        return Task.FromResult<IReadOnlyList<TimeRange>>(BusyIntervals.ToList());
    }

    public Task<Appointment> CreateAsync(
        Appointment appointment,
        CancellationToken cancellationToken = default)
    {
        appointment.Id = IdGenerator.NewId();
        Created.Add(appointment);
        return Task.FromResult(appointment);
    }

    public Task<Appointment?> GetByIdAsync(
        string appointmentId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Existing.FirstOrDefault(appointment => appointment.Id == appointmentId));

    public Task<bool> TryTransitionAsync(
        string appointmentId,
        AppointmentStatus expectedStatus,
        AppointmentStatus newStatus,
        PaymentMethod? paymentMethod,
        string? completedByUserId,
        string? cancelledByUserId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default)
    {
        var target = Existing.FirstOrDefault(appointment => appointment.Id == appointmentId);

        if (target is null || target.Status != expectedStatus)
        {
            return Task.FromResult(false);
        }

        target.Status = newStatus;
        target.UpdatedAt = updatedAt;

        if (paymentMethod.HasValue)
        {
            target.PaymentMethod = paymentMethod.Value;
        }

        if (!string.IsNullOrWhiteSpace(completedByUserId))
        {
            target.CompletedByUserId = completedByUserId;
        }

        if (!string.IsNullOrWhiteSpace(cancelledByUserId))
        {
            target.CancelledByUserId = cancelledByUserId;
        }

        return Task.FromResult(true);
    }
}
