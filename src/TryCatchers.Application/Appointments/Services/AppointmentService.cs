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
            clientUser = await GetActorAsync(normalizedUserId, cancellationToken);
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

    public async Task<AppointmentResponse> CompleteAsync(
        string currentUserId,
        string appointmentId,
        CompleteAppointmentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actor = await GetActorAsync(currentUserId, cancellationToken);

        if (!IsStaffRole(actor.Role))
        {
            throw new ForbiddenException("FORBIDDEN", "Only staff can complete appointments.");
        }

        if (string.IsNullOrWhiteSpace(request.PaymentMethod))
        {
            throw new BadRequestException("VALIDATION_ERROR", "paymentMethod is required.");
        }

        var paymentMethod = ParsePaymentMethod(request.PaymentMethod);
        var appointment = await GetAppointmentAsync(appointmentId, cancellationToken);

        if (!AppointmentLifecycleRules.CanComplete(appointment.Status))
        {
            throw new ConflictException(
                "APPOINTMENT_NOT_PENDING",
                "Only pending appointments can be completed.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var transitioned = await repository.TryTransitionAsync(
            appointment.Id,
            AppointmentStatus.Pending,
            AppointmentStatus.Completed,
            paymentMethod,
            actor.Id,
            cancelledByUserId: null,
            utcNow,
            cancellationToken);

        if (!transitioned)
        {
            throw new ConflictException(
                "APPOINTMENT_NOT_PENDING",
                "Only pending appointments can be completed.");
        }

        appointment.Status = AppointmentStatus.Completed;
        appointment.PaymentMethod = paymentMethod;
        appointment.CompletedByUserId = actor.Id;
        appointment.UpdatedAt = utcNow;

        return MapToResponse(appointment);
    }

    public async Task<AppointmentResponse> CancelAsync(
        string currentUserId,
        string appointmentId,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetActorAsync(currentUserId, cancellationToken);
        var isStaff = IsStaffRole(actor.Role);

        if (!isStaff && actor.Role != UserRoles.Client)
        {
            throw new ForbiddenException("FORBIDDEN", "The account cannot cancel appointments.");
        }

        var appointment = await GetAppointmentAsync(appointmentId, cancellationToken);

        if (!AppointmentLifecycleRules.CanCancel(appointment.Status))
        {
            throw new ConflictException(
                "APPOINTMENT_NOT_PENDING",
                "Only pending appointments can be cancelled.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (!isStaff)
        {
            if (appointment.Client.UserId != actor.Id)
            {
                throw new ForbiddenException(
                    "FORBIDDEN",
                    "Only the client who owns the appointment can cancel it.");
            }

            var settings = await repository.GetBusinessSettingsAsync(cancellationToken);

            if (settings is null)
            {
                throw new NotFoundException(
                    "BUSINESS_SETTINGS_NOT_FOUND",
                    "Business settings not found.");
            }

            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Timezone);

            if (!AppointmentLifecycleRules.CanCancelByClient(
                    appointment.Status,
                    appointment.Date,
                    appointment.StartTime,
                    utcNow,
                    settings.MinCancellationHours,
                    timeZone))
            {
                throw new ConflictException(
                    "CANCELLATION_WINDOW_EXCEEDED",
                    "The appointment cannot be cancelled within the required notice window.");
            }
        }

        var transitioned = await repository.TryTransitionAsync(
            appointment.Id,
            AppointmentStatus.Pending,
            AppointmentStatus.Cancelled,
            paymentMethod: null,
            completedByUserId: null,
            cancelledByUserId: actor.Id,
            utcNow,
            cancellationToken);

        if (!transitioned)
        {
            throw new ConflictException(
                "APPOINTMENT_NOT_PENDING",
                "Only pending appointments can be cancelled.");
        }

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledByUserId = actor.Id;
        appointment.UpdatedAt = utcNow;

        return MapToResponse(appointment);
    }

    private async Task<User> GetActorAsync(string currentUserId, CancellationToken cancellationToken)
    {
        var normalizedUserId = (currentUserId ?? string.Empty).Trim();

        if (normalizedUserId.Length == 0)
        {
            throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
        }

        var user = await userRepository.GetByIdAsync(normalizedUserId, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException("UNAUTHORIZED", "Authentication is required.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("ACCOUNT_INACTIVE", "The account is inactive.");
        }

        return user;
    }

    private async Task<Appointment> GetAppointmentAsync(
        string appointmentId,
        CancellationToken cancellationToken)
    {
        var normalizedId = (appointmentId ?? string.Empty).Trim();

        if (normalizedId.Length == 0)
        {
            throw new BadRequestException("VALIDATION_ERROR", "appointmentId is required.");
        }

        var appointment = await repository.GetByIdAsync(normalizedId, cancellationToken);

        if (appointment is null)
        {
            throw new NotFoundException("APPOINTMENT_NOT_FOUND", "Appointment not found.");
        }

        return appointment;
    }

    private static bool IsStaffRole(string? role) =>
        role == UserRoles.Admin || role == UserRoles.Operator;

    private static PaymentMethod ParsePaymentMethod(string value)
    {
        var trimmed = value.Trim();

        foreach (var name in Enum.GetNames<PaymentMethod>())
        {
            if (string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return Enum.Parse<PaymentMethod>(name);
            }
        }

        throw new BadRequestException(
            "VALIDATION_ERROR",
            "paymentMethod must be one of: " + string.Join(", ", Enum.GetNames<PaymentMethod>()) + ".");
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
