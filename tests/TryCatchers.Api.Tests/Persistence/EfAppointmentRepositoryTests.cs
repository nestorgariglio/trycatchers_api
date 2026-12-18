using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Appointments;
using TryCatchers.Infrastructure.Auth;
using TryCatchers.Infrastructure.Availability;
using TryCatchers.Infrastructure.BusinessSettings;
using TryCatchers.Infrastructure.Configuration;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;
using TryCatchers.Infrastructure.Seeding;

namespace TryCatchers.Api.Tests.Persistence;

public sealed class EfAppointmentRepositoryTests : IDisposable
{
    private static readonly DateTime CreatedAt = new(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _serviceProvider;
    private readonly string _staffUserId;
    private readonly string _serviceId;
    private readonly string _professionalId;

    public EfAppointmentRepositoryTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "Host=localhost;Database=trycatchers_test;Username=postgres;Password=postgres",
                ["JWT_SECRET"] = "test-super-secret-jwt-key-at-least-32-chars!",
                ["JWT_EXPIRATION_MINUTES"] = "60"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddPostgresDb();
        services.AddAuthInfrastructure();
        services.AddAvailabilityInfrastructure();
        services.AddAppointmentsInfrastructure();
        services.AddBusinessSettingsInfrastructure();

        services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
        services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
        services.RemoveAll<DbContextOptions>();
        services.RemoveAll<ApplicationDbContext>();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

        _serviceProvider = services.BuildServiceProvider();

        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.EnsureCreated();

        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var staff = userRepository.CreateAsync(new User
        {
            Name = "Operator",
            Email = "operator@trycatchers.local",
            Phone = "3794000000",
            PasswordHash = "hash",
            Role = UserRoles.Operator,
            IsActive = true
        }).GetAwaiter().GetResult();
        _staffUserId = staff.Id;

        var settings = BusinessSettingsDefaults.CreateEntity();
        settings.MinCancellationHours = 24;
        dbContext.BusinessSettings.Add(settings);

        var category = new ServiceCategoryRecord { Id = IdGenerator.NewId(), Name = "Barberia" };
        var service = new ServiceRecord
        {
            Id = IdGenerator.NewId(),
            CategoryId = category.Id,
            Name = "Corte Clasico",
            Price = 5000m,
            DurationMinutes = 30,
            IsActive = true
        };
        var professional = new ProfessionalRecord
        {
            Id = IdGenerator.NewId(),
            Name = "Lucas",
            Specialty = "Barbero",
            Phone = "3794111111",
            IsActive = true
        };

        dbContext.ServiceCategories.Add(category);
        dbContext.Services.Add(service);
        dbContext.Professionals.Add(professional);
        dbContext.SaveChanges();

        _serviceId = service.Id;
        _professionalId = professional.Id;
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _connection.Dispose();
    }

    private Appointment NewAppointment(
        string? clientUserId = null,
        AppointmentSource source = AppointmentSource.Web)
    {
        return new Appointment
        {
            Date = new DateOnly(2026, 12, 18),
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(9, 30),
            Service = new AppointmentServiceSnapshot(_serviceId, "Corte Clasico", 30, 5000m),
            Professional = new AppointmentProfessionalSnapshot(_professionalId, "Lucas"),
            Client = new AppointmentClientSnapshot(clientUserId, "Ana", "3794111222"),
            Source = source,
            CreatedByUserId = clientUserId ?? _staffUserId,
            Status = AppointmentStatus.Pending,
            CreatedAt = CreatedAt,
            UpdatedAt = CreatedAt
        };
    }

    [Fact]
    public async Task CreateAsync_PersistsSnapshotsAndGeneratedId()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();
        var appointment = NewAppointment(clientUserId: _staffUserId);

        var created = await repository.CreateAsync(appointment);

        Assert.Equal(24, created.Id.Length);
        Assert.Equal(created.Id, appointment.Id);

        var loaded = await repository.GetByIdAsync(created.Id);

        Assert.NotNull(loaded);
        Assert.Equal(new DateOnly(2026, 12, 18), loaded.Date);
        Assert.Equal(new TimeOnly(9, 0), loaded.StartTime);
        Assert.Equal(new TimeOnly(9, 30), loaded.EndTime);
        Assert.Equal(_serviceId, loaded.Service.Id);
        Assert.Equal("Corte Clasico", loaded.Service.Name);
        Assert.Equal(30, loaded.Service.DurationMinutes);
        Assert.Equal(5000m, loaded.Service.Price);
        Assert.Equal(_professionalId, loaded.Professional.Id);
        Assert.Equal("Lucas", loaded.Professional.Name);
        Assert.Equal(_staffUserId, loaded.Client.UserId);
        Assert.Equal("Ana", loaded.Client.Name);
        Assert.Equal("3794111222", loaded.Client.Phone);
        Assert.Equal(AppointmentSource.Web, loaded.Source);
        Assert.Equal(_staffUserId, loaded.CreatedByUserId);
        Assert.Equal(AppointmentStatus.Pending, loaded.Status);
        Assert.Null(loaded.PaymentMethod);
        Assert.Null(loaded.CompletedByUserId);
        Assert.Null(loaded.CancelledByUserId);
        Assert.Equal(CreatedAt, loaded.CreatedAt);
        Assert.Equal(CreatedAt, loaded.UpdatedAt);
    }

    [Fact]
    public async Task CreateAsync_StaffAppointment_PersistsNullClientUserId()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();

        var created = await repository.CreateAsync(
            NewAppointment(clientUserId: null, source: AppointmentSource.Staff));
        var loaded = await repository.GetByIdAsync(created.Id);

        Assert.NotNull(loaded);
        Assert.Null(loaded.Client.UserId);
        Assert.Equal("Ana", loaded.Client.Name);
        Assert.Equal(AppointmentSource.Staff, loaded.Source);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNullForUnknownId()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();

        Assert.Null(await repository.GetByIdAsync("does-not-exist"));
    }

    [Fact]
    public async Task TryTransitionAsync_CompletesOnlyPending_AndSetsPaymentAndAuditFields()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();
        var created = await repository.CreateAsync(NewAppointment(clientUserId: _staffUserId));
        var updatedAt = CreatedAt.AddHours(1);

        var completed = await repository.TryTransitionAsync(
            created.Id,
            AppointmentStatus.Pending,
            AppointmentStatus.Completed,
            PaymentMethod.Efectivo,
            _staffUserId,
            cancelledByUserId: null,
            updatedAt);

        Assert.True(completed);

        var stored = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(stored);
        Assert.Equal(AppointmentStatus.Completed, stored.Status);
        Assert.Equal(PaymentMethod.Efectivo, stored.PaymentMethod);
        Assert.Equal(_staffUserId, stored.CompletedByUserId);
        Assert.Null(stored.CancelledByUserId);
        Assert.Equal(updatedAt, stored.UpdatedAt);

        // A second transition from the same expected status must not apply.
        var again = await repository.TryTransitionAsync(
            created.Id,
            AppointmentStatus.Pending,
            AppointmentStatus.Cancelled,
            paymentMethod: null,
            completedByUserId: null,
            cancelledByUserId: _staffUserId,
            updatedAt.AddMinutes(5));

        Assert.False(again);
        var unchanged = await repository.GetByIdAsync(created.Id);
        Assert.Equal(AppointmentStatus.Completed, unchanged!.Status);
        Assert.Null(unchanged.CancelledByUserId);
    }

    [Fact]
    public async Task TryTransitionAsync_CancelsPending_AndSetsCancelledByUserId()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();
        var created = await repository.CreateAsync(NewAppointment(clientUserId: _staffUserId));
        var updatedAt = CreatedAt.AddHours(2);

        var cancelled = await repository.TryTransitionAsync(
            created.Id,
            AppointmentStatus.Pending,
            AppointmentStatus.Cancelled,
            paymentMethod: null,
            completedByUserId: null,
            cancelledByUserId: _staffUserId,
            updatedAt);

        Assert.True(cancelled);

        var stored = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(stored);
        Assert.Equal(AppointmentStatus.Cancelled, stored.Status);
        Assert.Equal(_staffUserId, stored.CancelledByUserId);
        Assert.Null(stored.PaymentMethod);
        Assert.Null(stored.CompletedByUserId);
        Assert.Equal(updatedAt, stored.UpdatedAt);
    }

    [Fact]
    public async Task TryTransitionAsync_ReturnsFalseForUnknownAppointment()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();

        var transitioned = await repository.TryTransitionAsync(
            "does-not-exist",
            AppointmentStatus.Pending,
            AppointmentStatus.Completed,
            PaymentMethod.Efectivo,
            _staffUserId,
            cancelledByUserId: null,
            CreatedAt);

        Assert.False(transitioned);
    }

    [Fact]
    public async Task GetProfessionalAndService_ProjectActiveFlagsAndDetails()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAppointmentRepository>();

        var professional = await repository.GetProfessionalAsync(_professionalId);
        var service = await repository.GetServiceAsync(_serviceId);

        Assert.NotNull(professional);
        Assert.Equal((_professionalId, "Lucas", true), (professional.Id, professional.Name, professional.IsActive));
        Assert.NotNull(service);
        Assert.Equal(
            (_serviceId, "Corte Clasico", 30, 5000m, true),
            (service.Id, service.Name, service.DurationMinutes, service.Price, service.IsActive));
        Assert.Null(await repository.GetProfessionalAsync("does-not-exist"));
        Assert.Null(await repository.GetServiceAsync("does-not-exist"));
    }

    [Fact]
    public async Task AvailabilityRepository_IncludesMinCancellationHoursFromSettings()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAvailabilityRepository>();

        var settings = await repository.GetBusinessSettingsAsync();

        Assert.NotNull(settings);
        Assert.Equal(BusinessSettingsDefaults.Timezone, settings.Timezone);
        Assert.Equal(24, settings.MinCancellationHours);
    }

    [Fact]
    public async Task BusinessSettingsRepository_RoundTripsUpdateWithScheduleAndHours()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBusinessSettingsRepository>();

        var current = await repository.GetBusinessSettingsAsync();
        Assert.NotNull(current);
        Assert.Equal(24, current.MinCancellationHours);
        Assert.Equal(7, current.Schedule.Count);

        current.BusinessName = "TryCatchers Renovado";
        current.Timezone = "America/Argentina/Cordoba";
        current.MinCancellationHours = 48;
        current.Schedule = Enumerable.Range(0, 7).Select(day => new TryCatchers.Domain.Settings.BusinessDaySchedule
        {
            DayOfWeek = day,
            IsOpen = day != 0,
            Shifts = day != 0
                ?
                [
                    new TryCatchers.Domain.Settings.BusinessShift { OpenTime = "10:00", CloseTime = "14:00" },
                    new TryCatchers.Domain.Settings.BusinessShift { OpenTime = "16:00", CloseTime = "20:00" }
                ]
                : []
        }).ToList();

        await repository.UpdateBusinessSettingsAsync(current);

        var updated = await repository.GetBusinessSettingsAsync();
        Assert.NotNull(updated);
        Assert.Equal(current.Id, updated.Id);
        Assert.Equal("TryCatchers Renovado", updated.BusinessName);
        Assert.Equal("America/Argentina/Cordoba", updated.Timezone);
        Assert.Equal(48, updated.MinCancellationHours);
        Assert.Equal(7, updated.Schedule.Count);
        Assert.False(updated.Schedule.Single(day => day.DayOfWeek == 0).IsOpen);
        Assert.Empty(updated.Schedule.Single(day => day.DayOfWeek == 0).Shifts);
        var monday = updated.Schedule.Single(day => day.DayOfWeek == 1);
        Assert.True(monday.IsOpen);
        Assert.Equal(["10:00", "16:00"], monday.Shifts.Select(shift => shift.OpenTime));
        Assert.Equal(["14:00", "20:00"], monday.Shifts.Select(shift => shift.CloseTime));
    }
}
