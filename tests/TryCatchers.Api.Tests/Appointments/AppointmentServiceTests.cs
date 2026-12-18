using System.Globalization;
using TryCatchers.Api.Tests.Auth;
using TryCatchers.Api.Tests.Availability;
using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Appointments.Services;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Exceptions;
using TryCatchers.Domain.Appointments;
using TryCatchers.Domain.Users;

namespace TryCatchers.Api.Tests.Appointments;

public class AppointmentServiceTests
{
    private const string Timezone = "America/Argentina/Buenos_Aires";
    private const string ClientUserId = "user-1";
    private const string StaffUserId = "staff-1";

    private static readonly DateTime UtcNow = new(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);

    private static TimeOnly At(string time) =>
        TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture);

    private static TimeRange Range(string start, string end) => new(At(start), At(end));

    private static InMemoryAppointmentRepository CreateRepository()
    {
        var schedule = new List<BusinessScheduleDay>();

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var isOpen = day != DayOfWeek.Sunday;
            schedule.Add(new BusinessScheduleDay(
                (int)day,
                isOpen,
                isOpen ? [Range("09:00", "18:00")] : []));
        }

        return new InMemoryAppointmentRepository
        {
            BusinessSettings = new BusinessScheduleInfo(Timezone, schedule)
        };
    }

    private static async Task<InMemoryUserRepository> CreateUserRepositoryAsync(bool isActive = true)
    {
        var repository = new InMemoryUserRepository();
        await repository.SeedAsync(new User
        {
            Id = ClientUserId,
            Name = "Ana Cliente",
            Email = "ana@example.com",
            Phone = "3794111222",
            PasswordHash = "hash",
            Role = UserRoles.Client,
            IsActive = isActive
        });
        return repository;
    }

    private static AppointmentService CreateService(
        InMemoryAppointmentRepository repository,
        InMemoryUserRepository userRepository) =>
        new(repository, userRepository, new KeyedAppointmentBookingLock(), new FixedTimeProvider(UtcNow));

    private static CreateAppointmentRequest WebRequest(
        string professionalId = "pro",
        string serviceId = "svc",
        string date = "2026-12-18",
        string startTime = "09:00") => new()
        {
            ProfessionalId = professionalId,
            ServiceId = serviceId,
            Date = date,
            StartTime = startTime
        };

    private static CreateStaffAppointmentRequest StaffRequest(
        string clientName = "  Juan Perez  ",
        string clientPhone = " 3794555666 ",
        string date = "2026-12-18",
        string startTime = "09:00") => new()
        {
            ProfessionalId = "pro",
            ServiceId = "svc",
            Date = date,
            StartTime = startTime,
            ClientName = clientName,
            ClientPhone = clientPhone
        };

    [Fact]
    public async Task CreateWebAsync_CreatesPendingWebAppointment_WithSnapshotsAndServerComputedEnd()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var response = await service.CreateWebAsync(ClientUserId, WebRequest());

        Assert.False(string.IsNullOrWhiteSpace(response.Id));
        Assert.Equal("2026-12-18", response.Date);
        Assert.Equal("09:00", response.StartTime);
        Assert.Equal("09:30", response.EndTime);
        Assert.Equal("Pending", response.Status);
        Assert.Equal("Web", response.Source);
        Assert.Null(response.PaymentMethod);
        Assert.Equal(ClientUserId, response.CreatedByUserId);
        Assert.Equal("svc", response.Service.Id);
        Assert.Equal("Corte", response.Service.Name);
        Assert.Equal(30, response.Service.DurationMinutes);
        Assert.Equal(5000m, response.Service.Price);
        Assert.Equal("pro", response.Professional.Id);
        Assert.Equal("Lucas", response.Professional.Name);
        Assert.Equal(ClientUserId, response.Client.UserId);
        Assert.Equal("Ana Cliente", response.Client.Name);
        Assert.Equal("3794111222", response.Client.Phone);
        Assert.Equal(UtcNow, response.CreatedAt);
        Assert.Equal(UtcNow, response.UpdatedAt);
        Assert.Single(repository.Created);
    }

    [Fact]
    public async Task CreateStaffAsync_CreatesStaffAppointment_WithNullClientUserId_AndTrimmedClientData()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var response = await service.CreateStaffAsync(StaffUserId, StaffRequest());

        Assert.Equal("Staff", response.Source);
        Assert.Equal(StaffUserId, response.CreatedByUserId);
        Assert.Null(response.Client.UserId);
        Assert.Equal("Juan Perez", response.Client.Name);
        Assert.Equal("3794555666", response.Client.Phone);
        Assert.Single(repository.Created);
    }

    [Theory]
    [InlineData("", "3794555666")]
    [InlineData("   ", "3794555666")]
    [InlineData("Juan Perez", "")]
    public async Task CreateStaffAsync_WithoutClientNameOrPhone_ThrowsValidationError(
        string clientName,
        string clientPhone)
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateStaffAsync(StaffUserId, StaffRequest(clientName, clientPhone)));

        Assert.Equal("VALIDATION_ERROR", exception.Code);
    }

    [Fact]
    public async Task CreateWebAsync_WhenUserIsMissingOrInactive_IsRejected()
    {
        var repository = CreateRepository();

        var missingUserService = CreateService(repository, new InMemoryUserRepository());
        var missing = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            missingUserService.CreateWebAsync(ClientUserId, WebRequest()));
        Assert.Equal("UNAUTHORIZED", missing.Code);

        var inactiveUserService = CreateService(repository, await CreateUserRepositoryAsync(isActive: false));
        var inactive = await Assert.ThrowsAsync<ForbiddenException>(() =>
            inactiveUserService.CreateWebAsync(ClientUserId, WebRequest()));
        Assert.Equal("ACCOUNT_INACTIVE", inactive.Code);
    }

    [Theory]
    [InlineData("2026-12-20", "09:00")]
    [InlineData("2026-12-18", "17:45")]
    public async Task CreateWebAsync_WhenOutsideAnOpenShift_ThrowsBadRequest(
        string date,
        string startTime)
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest(date: date, startTime: startTime)));

        Assert.Equal("OUTSIDE_BUSINESS_HOURS", exception.Code);
    }

    [Fact]
    public async Task CreateWebAsync_WhenStartIsInThePast_ThrowsBadRequest()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest(date: "2026-12-16", startTime: "09:00")));

        Assert.Equal("APPOINTMENT_IN_PAST", exception.Code);
    }

    [Fact]
    public async Task CreateWebAsync_WhenItOverlapsAnExistingAppointment_ThrowsConflict_AndDoesNotCreate()
    {
        var repository = CreateRepository();
        repository.BusyIntervals.Add(Range("09:15", "09:45"));
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest()));

        Assert.Equal("APPOINTMENT_OVERLAP", exception.Code);
        Assert.Empty(repository.Created);
    }

    [Fact]
    public async Task CreateWebAsync_WhenProfessionalOrServiceIsMissingOrInactive_ThrowsNotFound()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        repository.Professional = null;
        var missingProfessional = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest()));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", missingProfessional.Code);

        repository.Professional = new AppointmentProfessionalInfo("pro", "Lucas", false);
        var inactiveProfessional = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest()));
        Assert.Equal("PROFESSIONAL_NOT_FOUND", inactiveProfessional.Code);

        repository.Professional = new AppointmentProfessionalInfo("pro", "Lucas", true);
        repository.Service = new AppointmentServiceInfo("svc", "Corte", 30, 5000m, false);
        var inactiveService = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest()));
        Assert.Equal("SERVICE_NOT_FOUND", inactiveService.Code);
    }

    [Fact]
    public async Task CreateWebAsync_WhenItWouldCrossMidnight_ThrowsInvalidTimeRange()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateWebAsync(ClientUserId, WebRequest(startTime: "23:45")));

        Assert.Equal("INVALID_TIME_RANGE", exception.Code);
    }

    [Theory]
    [InlineData("", "svc", "2026-12-18", "09:00")]
    [InlineData("pro", "", "2026-12-18", "09:00")]
    [InlineData("pro", "svc", "18/12/2026", "09:00")]
    [InlineData("pro", "svc", "2026-12-18", "9:00")]
    public async Task CreateWebAsync_WithInvalidQuery_ThrowsValidationError(
        string professionalId,
        string serviceId,
        string date,
        string startTime)
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateWebAsync(
                ClientUserId,
                WebRequest(professionalId, serviceId, date, startTime)));

        Assert.Equal("VALIDATION_ERROR", exception.Code);
    }

    [Fact]
    public async Task CreateWebAsync_WithoutAuthenticatedUser_ThrowsUnauthorized()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.CreateWebAsync("   ", WebRequest()));

        Assert.Equal("UNAUTHORIZED", exception.Code);
    }

    private static async Task SeedStaffAsync(
        InMemoryUserRepository userRepository,
        string role = UserRoles.Operator,
        bool isActive = true)
    {
        await userRepository.SeedAsync(new User
        {
            Id = StaffUserId,
            Name = "Operador",
            Email = "ops@example.com",
            Phone = "3794000001",
            PasswordHash = "hash",
            Role = role,
            IsActive = isActive
        });
    }

    private static Appointment SeedAppointment(
        InMemoryAppointmentRepository repository,
        string id = "appt-1",
        AppointmentStatus status = AppointmentStatus.Pending,
        string? clientUserId = ClientUserId,
        string date = "2026-12-18",
        string startTime = "09:00",
        int durationMinutes = 30)
    {
        var start = At(startTime);
        var appointment = new Appointment
        {
            Id = id,
            Date = DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            StartTime = start,
            EndTime = start.AddMinutes(durationMinutes),
            Service = new AppointmentServiceSnapshot("svc", "Corte", durationMinutes, 5000m),
            Professional = new AppointmentProfessionalSnapshot("pro", "Lucas"),
            Client = new AppointmentClientSnapshot(clientUserId, "Ana Cliente", "3794111222"),
            Source = AppointmentSource.Web,
            CreatedByUserId = clientUserId ?? StaffUserId,
            Status = status,
            PaymentMethod = status == AppointmentStatus.Completed ? PaymentMethod.Efectivo : null,
            CompletedByUserId = status == AppointmentStatus.Completed ? StaffUserId : null,
            CancelledByUserId = status == AppointmentStatus.Cancelled ? StaffUserId : null,
            CreatedAt = UtcNow.AddDays(-1),
            UpdatedAt = UtcNow.AddDays(-1)
        };

        repository.Existing.Add(appointment);
        return appointment;
    }

    [Fact]
    public async Task CompleteAsync_ByOperator_CompletesPendingAppointment_WithPaymentAndAudit()
    {
        var repository = CreateRepository();
        SeedAppointment(repository);
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository);
        var service = CreateService(repository, userRepository);

        var response = await service.CompleteAsync(
            StaffUserId,
            "appt-1",
            new CompleteAppointmentRequest { PaymentMethod = "  tarjetaDebito " });

        Assert.Equal("Completed", response.Status);
        Assert.Equal("TarjetaDebito", response.PaymentMethod);
        Assert.Equal(StaffUserId, response.CompletedByUserId);
        Assert.Null(response.CancelledByUserId);
        Assert.Equal(UtcNow, response.UpdatedAt);
        Assert.Equal(AppointmentStatus.Completed, repository.Existing[0].Status);
        Assert.Equal(PaymentMethod.TarjetaDebito, repository.Existing[0].PaymentMethod);
    }

    [Fact]
    public async Task CompleteAsync_ByAdmin_CompletesPendingAppointment()
    {
        var repository = CreateRepository();
        SeedAppointment(repository);
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository, UserRoles.Admin);
        var service = CreateService(repository, userRepository);

        var response = await service.CompleteAsync(
            StaffUserId,
            "appt-1",
            new CompleteAppointmentRequest { PaymentMethod = "Efectivo" });

        Assert.Equal("Completed", response.Status);
        Assert.Equal(StaffUserId, response.CompletedByUserId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Bitcoin")]
    [InlineData("1")]
    public async Task CompleteAsync_WithInvalidPaymentMethod_ThrowsValidationError(string paymentMethod)
    {
        var repository = CreateRepository();
        SeedAppointment(repository);
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository);
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CompleteAsync(
                StaffUserId,
                "appt-1",
                new CompleteAppointmentRequest { PaymentMethod = paymentMethod }));

        Assert.Equal("VALIDATION_ERROR", exception.Code);
        Assert.Equal(AppointmentStatus.Pending, repository.Existing[0].Status);
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    public async Task CompleteAsync_WhenNotPending_ThrowsConflict(AppointmentStatus status)
    {
        var repository = CreateRepository();
        SeedAppointment(repository, status: status);
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository);
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CompleteAsync(
                StaffUserId,
                "appt-1",
                new CompleteAppointmentRequest { PaymentMethod = "Efectivo" }));

        Assert.Equal("APPOINTMENT_NOT_PENDING", exception.Code);
    }

    [Fact]
    public async Task CompleteAsync_WhenAppointmentMissing_ThrowsNotFound()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository);
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CompleteAsync(
                StaffUserId,
                "missing",
                new CompleteAppointmentRequest { PaymentMethod = "Efectivo" }));

        Assert.Equal("APPOINTMENT_NOT_FOUND", exception.Code);
    }

    [Fact]
    public async Task CompleteAsync_ByClient_IsForbidden()
    {
        var repository = CreateRepository();
        SeedAppointment(repository);
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CompleteAsync(
                ClientUserId,
                "appt-1",
                new CompleteAppointmentRequest { PaymentMethod = "Efectivo" }));

        Assert.Equal("FORBIDDEN", exception.Code);
        Assert.Equal(AppointmentStatus.Pending, repository.Existing[0].Status);
    }

    [Fact]
    public async Task CancelAsync_ByOwnerClient_WithinWindow_CancelsAppointment()
    {
        var repository = CreateRepository();
        SeedAppointment(repository);
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var response = await service.CancelAsync(ClientUserId, "appt-1");

        Assert.Equal("Cancelled", response.Status);
        Assert.Equal(ClientUserId, response.CancelledByUserId);
        Assert.Null(response.CompletedByUserId);
        Assert.Equal(UtcNow, response.UpdatedAt);
        Assert.Equal(AppointmentStatus.Cancelled, repository.Existing[0].Status);
    }

    [Fact]
    public async Task CancelAsync_ByClient_InsideNoticeWindow_ThrowsConflict()
    {
        var repository = CreateRepository();
        repository.BusinessSettings = new BusinessScheduleInfo(
            Timezone,
            repository.BusinessSettings!.Schedule,
            MinCancellationHours: 48);
        SeedAppointment(repository);
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CancelAsync(ClientUserId, "appt-1"));

        Assert.Equal("CANCELLATION_WINDOW_EXCEEDED", exception.Code);
        Assert.Equal(AppointmentStatus.Pending, repository.Existing[0].Status);
    }

    [Fact]
    public async Task CancelAsync_ByClient_AfterStart_ThrowsConflict()
    {
        var repository = CreateRepository();
        SeedAppointment(
            repository,
            date: "2026-12-16",
            startTime: "09:00");
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CancelAsync(ClientUserId, "appt-1"));

        Assert.Equal("CANCELLATION_WINDOW_EXCEEDED", exception.Code);
    }

    [Fact]
    public async Task CancelAsync_ByClient_OnAnotherClientsAppointment_IsForbidden()
    {
        var repository = CreateRepository();
        SeedAppointment(repository, clientUserId: "someone-else");
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CancelAsync(ClientUserId, "appt-1"));

        Assert.Equal("FORBIDDEN", exception.Code);
        Assert.Equal(AppointmentStatus.Pending, repository.Existing[0].Status);
    }

    [Fact]
    public async Task CancelAsync_ByClient_OnStaffAppointmentWithNullClient_IsForbidden()
    {
        var repository = CreateRepository();
        SeedAppointment(repository, clientUserId: null);
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CancelAsync(ClientUserId, "appt-1"));

        Assert.Equal("FORBIDDEN", exception.Code);
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    public async Task CancelAsync_WhenNotPending_ThrowsConflict(AppointmentStatus status)
    {
        var repository = CreateRepository();
        SeedAppointment(repository, status: status);
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository);
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CancelAsync(StaffUserId, "appt-1"));

        Assert.Equal("APPOINTMENT_NOT_PENDING", exception.Code);
    }

    [Theory]
    [InlineData(UserRoles.Operator)]
    [InlineData(UserRoles.Admin)]
    public async Task CancelAsync_ByStaff_CancelsPendingAppointment_EvenAfterStart(string role)
    {
        var repository = CreateRepository();
        SeedAppointment(
            repository,
            date: "2026-12-16",
            startTime: "08:00",
            clientUserId: null);
        var userRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(userRepository, role);
        var service = CreateService(repository, userRepository);

        var response = await service.CancelAsync(StaffUserId, "appt-1");

        Assert.Equal("Cancelled", response.Status);
        Assert.Equal(StaffUserId, response.CancelledByUserId);
        Assert.Equal(AppointmentStatus.Cancelled, repository.Existing[0].Status);
    }

    [Fact]
    public async Task CancelAsync_WhenAppointmentMissing_ThrowsNotFound()
    {
        var repository = CreateRepository();
        var userRepository = await CreateUserRepositoryAsync();
        var service = CreateService(repository, userRepository);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CancelAsync(ClientUserId, "missing"));

        Assert.Equal("APPOINTMENT_NOT_FOUND", exception.Code);
    }

    [Fact]
    public async Task CompleteAndCancelAsync_WhenActorIsMissingOrInactive_AreRejected()
    {
        var repository = CreateRepository();
        SeedAppointment(repository);
        var service = CreateService(repository, new InMemoryUserRepository());

        var missing = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.CancelAsync(StaffUserId, "appt-1"));
        Assert.Equal("UNAUTHORIZED", missing.Code);

        var inactiveRepository = await CreateUserRepositoryAsync();
        await SeedStaffAsync(inactiveRepository, isActive: false);
        var inactiveService = CreateService(repository, inactiveRepository);

        var inactive = await Assert.ThrowsAsync<ForbiddenException>(() =>
            inactiveService.CompleteAsync(
                StaffUserId,
                "appt-1",
                new CompleteAppointmentRequest { PaymentMethod = "Efectivo" }));
        Assert.Equal("ACCOUNT_INACTIVE", inactive.Code);
    }
}
