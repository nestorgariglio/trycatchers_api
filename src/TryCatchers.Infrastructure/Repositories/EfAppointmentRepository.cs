using Microsoft.EntityFrameworkCore;
using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Infrastructure.Repositories;

/// <summary>
/// EF Core persistence adapter for appointments. Business settings and busy intervals
/// are delegated to <see cref="IAvailabilityRepository"/> so both endpoints share the same
/// projection and time parsing rules.
/// </summary>
public sealed class EfAppointmentRepository(
    ApplicationDbContext dbContext,
    IAvailabilityRepository availabilityRepository) : IAppointmentRepository
{
    public async Task<AppointmentProfessionalInfo?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(professionalId))
        {
            return null;
        }

        return await dbContext.Professionals
            .AsNoTracking()
            .Where(p => p.Id == professionalId)
            .Select(p => new AppointmentProfessionalInfo(p.Id, p.Name, p.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AppointmentServiceInfo?> GetServiceAsync(
        string serviceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serviceId))
        {
            return null;
        }

        return await dbContext.Services
            .AsNoTracking()
            .Where(s => s.Id == serviceId)
            .Select(s => new AppointmentServiceInfo(
                s.Id,
                s.Name,
                s.DurationMinutes,
                s.Price,
                s.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default) =>
        availabilityRepository.GetBusinessSettingsAsync(cancellationToken);

    public Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default) =>
        availabilityRepository.GetBusyIntervalsAsync(professionalId, date, cancellationToken);

    public async Task<Appointment> CreateAsync(
        Appointment appointment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        var entity = MapToRecord(appointment);
        dbContext.Appointments.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        appointment.Id = entity.Id;
        return appointment;
    }

    public async Task<Appointment?> GetByIdAsync(
        string appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(appointmentId))
        {
            return null;
        }

        var entity = await dbContext.Appointments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        return entity is null ? null : MapToAppointment(entity);
    }

    public async Task<bool> TryTransitionAsync(
        string appointmentId,
        AppointmentStatus expectedStatus,
        AppointmentStatus newStatus,
        PaymentMethod? paymentMethod,
        string? completedByUserId,
        string? cancelledByUserId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(appointmentId))
        {
            return false;
        }

        // Optimistic concurrency on the expected status: the transition only applies while
        // the stored appointment is still pending, preventing double completion or cancellation.
        var affected = await dbContext.Appointments
            .Where(a => a.Id == appointmentId && a.Status == expectedStatus)
            .ExecuteUpdateAsync(
                setters =>
                {
                    setters.SetProperty(a => a.Status, newStatus);
                    setters.SetProperty(a => a.UpdatedAt, updatedAt);

                    if (paymentMethod.HasValue)
                    {
                        setters.SetProperty(a => a.PaymentMethod, paymentMethod);
                    }

                    if (!string.IsNullOrWhiteSpace(completedByUserId))
                    {
                        setters.SetProperty(a => a.CompletedByUserId, completedByUserId);
                    }

                    if (!string.IsNullOrWhiteSpace(cancelledByUserId))
                    {
                        setters.SetProperty(a => a.CancelledByUserId, cancelledByUserId);
                    }
                },
                cancellationToken);

        return affected > 0;
    }

    internal static Appointment MapToAppointment(AppointmentRecord entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new Appointment
        {
            Id = entity.Id,
            Date = entity.Date,
            StartTime = entity.StartTime,
            EndTime = entity.EndTime,
            Service = new AppointmentServiceSnapshot(
                entity.ServiceId,
                entity.ServiceName,
                entity.ServiceDurationMinutes,
                entity.ServicePrice),
            Professional = new AppointmentProfessionalSnapshot(
                entity.ProfessionalId,
                entity.ProfessionalName),
            Client = new AppointmentClientSnapshot(
                entity.ClientUserId,
                entity.ClientName,
                entity.ClientPhone),
            Source = entity.Source,
            CreatedByUserId = entity.CreatedByUserId,
            Status = entity.Status,
            PaymentMethod = entity.PaymentMethod,
            CompletedByUserId = entity.CompletedByUserId,
            CancelledByUserId = entity.CancelledByUserId,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt
        };
    }

    internal static AppointmentRecord MapToRecord(Appointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);

        return new AppointmentRecord
        {
            Id = string.IsNullOrWhiteSpace(appointment.Id) ? IdGenerator.NewId() : appointment.Id,
            Date = appointment.Date,
            StartTime = appointment.StartTime,
            EndTime = appointment.EndTime,
            ServiceId = appointment.Service.Id,
            ServiceName = appointment.Service.Name,
            ServiceDurationMinutes = appointment.Service.DurationMinutes,
            ServicePrice = appointment.Service.Price,
            ProfessionalId = appointment.Professional.Id,
            ProfessionalName = appointment.Professional.Name,
            ClientUserId = appointment.Client.UserId,
            ClientName = appointment.Client.Name,
            ClientPhone = appointment.Client.Phone,
            Source = appointment.Source,
            CreatedByUserId = appointment.CreatedByUserId,
            Status = appointment.Status,
            PaymentMethod = appointment.PaymentMethod,
            CompletedByUserId = appointment.CompletedByUserId,
            CancelledByUserId = appointment.CancelledByUserId,
            CreatedAt = appointment.CreatedAt,
            UpdatedAt = appointment.UpdatedAt
        };
    }
}
