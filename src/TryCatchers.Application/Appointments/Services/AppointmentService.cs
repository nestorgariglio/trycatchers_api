using System.Globalization;
using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Appointments;
using TryCatchers.Domain.Users;

namespace TryCatchers.Application.Appointments.Services;

public sealed class AppointmentService(
    IAppointmentRepository repository,
    IUserRepository userRepository,
    IAppointmentBookingLock bookingLock,
    TimeProvider timeProvider) : IAppointmentService
{
    public Task<AppointmentResponse> CreateWebAsync(
        string currentUserId,
        CreateAppointmentRequest request,
        CancellationToken cancellationToken = default) =>
        CreateAsync(currentUserId, request, isStaff: false, null, null, cancellationToken);

    public Task<AppointmentResponse> CreateStaffAsync(
        string currentUserId,
        CreateStaffAppointmentRequest request,
        CancellationToken cancellationToken = default) =>
        CreateAsync(
            currentUserId,
            request,
            isStaff: true,
            request.ClientName,
            request.ClientPhone,
            cancellationToken);

    private async Task<AppointmentResponse> CreateAsync(
        string currentUserId,
        CreateAppointmentRequest request,
        bool isStaff,
        string? staffClientName,
        string? staffClientPhone,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedUserId = (currentUserId ?? string.Empty).Trim();
        if (normalizedUserId.Length == 0)
        {
            throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
        }

        var professionalId = (request.ProfessionalId ?? string.Empty).Trim();
        var serviceId = (request.ServiceId ?? string.Empty).Trim();

        if (professionalId.Length == 0 ||
            serviceId.Length == 0 ||
            string.IsNullOrWhiteSpace(request.Date) ||
            string.IsNullOrWhiteSpace(request.StartTime))
        {
            throw new BadRequestException(
                "VALIDATION_ERROR",
                "professionalId, serviceId, date and startTime are required.");
        }

        if (!DateOnly.TryParseExact(
                request.Date.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
        {
            throw new BadRequestException("VALIDATION_ERROR", "date must use the YYYY-MM-DD format.");
        }

        if (!TimeOnly.TryParseExact(
                request.StartTime.Trim(),
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var startTime))
        {
            throw new BadRequestException("VALIDATION_ERROR", "startTime must use the HH:mm format.");
        }

        var clientName = string.Empty;
        var clientPhone = string.Empty;

        if (isStaff)
        {
            clientName = (staffClientName ?? string.Empty).Trim();
            clientPhone = (staffClientPhone ?? string.Empty).Trim();

            if (clientName.Length == 0 || clientPhone.Length == 0)
            {
                throw new BadRequestException(
                    "VALIDATION_ERROR",
                    "clientName and clientPhone are required.");
            }
        }

        var settings = await repository.GetBusinessSettingsAsync(cancellationToken);

        if (settings is null)
        {
            throw new NotFoundException("BUSINESS_SETTINGS_NOT_FOUND", "Business settings not found.");
        }

        var professional = await repository.GetProfessionalAsync(professionalId, cancellationToken);

        if (professional is null || !professional.IsActive)
        {
            throw new NotFoundException("PROFESSIONAL_NOT_FOUND", "Professional not found.");
        }

        var service = await repository.GetServiceAsync(serviceId, cancellationToken);

        if (service is null || !service.IsActive)
        {
            throw new NotFoundException("SERVICE_NOT_FOUND", "Service not found.");
        }

        User? clientUser = null;

        if (!isStaff)
        {
            clientUser = await userRepository.GetByIdAsync(normalizedUserId, cancellationToken);

            if (clientUser is null)
            {
                throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
            }

            if (!clientUser.IsActive)
            {
                throw new ForbiddenException("ACCOUNT_INACTIVE", "The account is inactive.");
            }
        }

        if (!AppointmentCreationRules.TryCreateInterval(startTime, service.DurationMinutes, out var interval))
        {
            throw new BadRequestException(
                "INVALID_TIME_RANGE",
                "The appointment must end before midnight.");
        }

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Timezone);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (!AppointmentCreationRules.IsFuture(date, startTime, utcNow, timeZone))
        {
            throw new BadRequestException(
                "APPOINTMENT_IN_PAST",
                "The appointment start must be in the future.");
        }

        var day = settings.Schedule.FirstOrDefault(
            scheduleDay => scheduleDay.DayOfWeek == (int)date.DayOfWeek);

        if (day is null ||
            !day.IsOpen ||
            !AppointmentCreationRules.FitsInsideOpenShift(interval, day.Shifts))
        {
            throw new BadRequestException(
                "OUTSIDE_BUSINESS_HOURS",
                "The appointment must fit inside an open business shift.");
        }

        await using var bookingScope = await bookingLock.AcquireAsync(
            professionalId,
            date,
            cancellationToken);

        var busyIntervals = await repository.GetBusyIntervalsAsync(
            professionalId,
            date,
            cancellationToken);

        if (OverlapRules.OverlapsAny(interval, busyIntervals))
        {
            throw new ConflictException(
                "APPOINTMENT_OVERLAP",
                "The professional already has an appointment in that time range.");
        }

        var appointment = new Appointment
        {
            Date = date,
            StartTime = startTime,
            EndTime = interval.End,
            Service = new AppointmentServiceSnapshot(
                service.Id,
                service.Name,
                service.DurationMinutes,
                service.Price),
            Professional = new AppointmentProfessionalSnapshot(professional.Id, professional.Name),
            Client = isStaff
                ? new AppointmentClientSnapshot(null, clientName, clientPhone)
                : new AppointmentClientSnapshot(
                    clientUser!.Id,
                    clientUser.Name,
                    clientUser.Phone ?? string.Empty),
            Source = isStaff ? AppointmentSource.Staff : AppointmentSource.Web,
            CreatedByUserId = normalizedUserId,
            Status = AppointmentStatus.Pending,
            PaymentMethod = null,
            CompletedByUserId = null,
            CancelledByUserId = null,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        var created = await repository.CreateAsync(appointment, cancellationToken);
        return MapToResponse(created);
    }

    private static AppointmentResponse MapToResponse(Appointment appointment) =>
        new(
            appointment.Id,
            appointment.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            appointment.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
            appointment.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture),
            new AppointmentServiceResponse(
                appointment.Service.Id,
                appointment.Service.Name,
                appointment.Service.DurationMinutes,
                appointment.Service.Price),
            new AppointmentProfessionalResponse(
                appointment.Professional.Id,
                appointment.Professional.Name),
            new AppointmentClientResponse(
                appointment.Client.UserId,
                appointment.Client.Name,
                appointment.Client.Phone),
            appointment.Source.ToString(),
            appointment.CreatedByUserId,
            appointment.Status.ToString(),
            appointment.PaymentMethod?.ToString(),
            appointment.CompletedByUserId,
            appointment.CancelledByUserId,
            appointment.CreatedAt,
            appointment.UpdatedAt);
}
