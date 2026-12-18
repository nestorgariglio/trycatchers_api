using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Health;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Domain.Professionals;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;
using TryCatchers.Infrastructure.Availability;
using TryCatchers.Infrastructure.Configuration;
using TryCatchers.Infrastructure.Health;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;
using TryCatchers.Infrastructure.Professionals;
using TryCatchers.Infrastructure.Seeding;

namespace TryCatchers.Api.Tests.Persistence;

public sealed class EfRepositoriesAndSeedersTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _serviceProvider;

    public EfRepositoriesAndSeedersTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "Host=localhost;Database=trycatchers_test;Username=postgres;Password=postgres",
                ["JWT_SECRET"] = "test-super-secret-jwt-key-at-least-32-chars!",
                ["SEED_ADMIN_EMAIL"] = "admin@trycatchers.local",
                ["SEED_ADMIN_PASSWORD"] = "AdminPass123!",
                ["SEED_ADMIN_NAME"] = "Admin TryCatchers"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddPostgresDb();
        services.AddAuthInfrastructure();
        services.AddProfessionalsInfrastructure();
        services.AddAvailabilityInfrastructure();
        services.AddSeeding();
        services.AddScoped<IDatabaseHealthChecker, PostgresHealthChecker>();

        services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
        services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
        services.RemoveAll<DbContextOptions>();
        services.RemoveAll<ApplicationDbContext>();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

        _serviceProvider = services.BuildServiceProvider();

        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Seeders_PopulateRolesAdminAndDefaultBusinessSettings_Idempotently()
    {
        var hostedServices = _serviceProvider.GetServices<IHostedService>().ToList();
        foreach (var service in hostedServices)
        {
            await service.StartAsync(CancellationToken.None);
        }

        // Running startup seeders a second time must be a safe no-op.
        foreach (var service in hostedServices)
        {
            await service.StartAsync(CancellationToken.None);
        }

        using var scope = _serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True(await roleManager.RoleExistsAsync(UserRoles.Admin));
        Assert.True(await roleManager.RoleExistsAsync(UserRoles.Operator));
        Assert.True(await roleManager.RoleExistsAsync(UserRoles.Client));

        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var admin = await userRepository.GetByEmailAsync("ADMIN@trycatchers.local");
        Assert.NotNull(admin);
        Assert.Equal("Admin TryCatchers", admin.Name);
        Assert.Equal(UserRoles.Admin, admin.Role);
        Assert.True(admin.IsActive);

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
        Assert.True(hasher.VerifyPassword(admin, admin.PasswordHash, "AdminPass123!"));

        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var settings = await dbContext.BusinessSettings
            .Include(x => x.Schedule)
            .ThenInclude(x => x.Shifts)
            .SingleAsync();
        Assert.Equal(BusinessSettingsDefaults.SingletonId, settings.Id);
        Assert.Equal(BusinessSettingsDefaults.Timezone, settings.Timezone);
        Assert.Equal(7, settings.Schedule.Count);
        Assert.False(settings.Schedule.Single(d => d.DayOfWeek == 0).IsOpen);
        Assert.True(settings.Schedule.Single(d => d.DayOfWeek == 1).IsOpen);

        var healthChecker = scope.ServiceProvider.GetRequiredService<IDatabaseHealthChecker>();
        Assert.True(await healthChecker.PingAsync());
    }

    [Fact]
    public async Task EfUserRepository_PersistsUserWithRole_AndThrowsConflictOnDuplicateEmail()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();

        var user = new User
        {
            Name = "Lucia Perez",
            Email = "lucia.perez@example.com",
            Phone = "3794112233",
            Role = UserRoles.Client,
            IsActive = true
        };
        user.PasswordHash = hasher.HashPassword(user, "Password123!");

        var created = await repository.CreateAsync(user);
        Assert.Equal(24, created.Id.Length);
        Assert.Equal(UserRoles.Client, created.Role);

        var byEmail = await repository.GetByEmailAsync("  LUCIA.PEREZ@EXAMPLE.COM ");
        var byId = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(byEmail);
        Assert.NotNull(byId);
        Assert.Equal(created.Id, byEmail.Id);
        Assert.Equal("lucia.perez@example.com", byId.Email);

        var duplicate = new User
        {
            Name = "Duplicate",
            Email = "LUCIA.PEREZ@example.com",
            Phone = "3794999999",
            PasswordHash = hasher.HashPassword(user, "Password123!"),
            Role = UserRoles.Client,
            IsActive = true
        };

        var conflict = await Assert.ThrowsAsync<ConflictException>(() => repository.CreateAsync(duplicate));
        Assert.Equal("EMAIL_ALREADY_EXISTS", conflict.Code);
    }

    [Theory]
    [InlineData("user+tag@example.com")]
    [InlineData("o'connor@example.com")]
    [InlineData("test!1@example.com")]
    public async Task EfUserRepository_CreateAsync_SupportsValidRfcEmailCharacters(string email)
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();

        var user = new User
        {
            Name = "Special Email",
            Email = email,
            Phone = "3794123456",
            Role = UserRoles.Client,
            IsActive = true
        };
        user.PasswordHash = hasher.HashPassword(user, "Password123!");

        var created = await repository.CreateAsync(user);
        Assert.Equal(email.ToLowerInvariant(), created.Email);
        Assert.Equal(UserRoles.Client, created.Role);
    }

    [Fact]
    public async Task EfAdminSeeder_PromotesExistingNonAdminUser_ToEffectiveAdminRole()
    {
        using (var setupScope = _serviceProvider.CreateScope())
        {
            var repo = setupScope.ServiceProvider.GetRequiredService<IUserRepository>();
            await repo.CreateAsync(new User
            {
                Name = "Existing Client",
                Email = "admin@trycatchers.local",
                Phone = "3794000001",
                PasswordHash = "hash",
                Role = UserRoles.Client,
                IsActive = true
            });
        }

        foreach (var service in _serviceProvider.GetServices<IHostedService>())
        {
            await service.StartAsync(CancellationToken.None);
        }

        using var verifyScope = _serviceProvider.CreateScope();
        var verifyRepo = verifyScope.ServiceProvider.GetRequiredService<IUserRepository>();
        var promoted = await verifyRepo.GetByEmailAsync("admin@trycatchers.local");
        Assert.NotNull(promoted);
        Assert.Equal(UserRoles.Admin, promoted.Role);
    }

    [Fact]
    public async Task EfProfessionalRepository_SupportsCreateListUpdateStatusToggleAndNullOnMissing()
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IProfessionalRepository>();

        var zoe = await repository.CreateAsync(new Professional
        {
            Name = "Zoe Gomez",
            Specialty = "Estetica",
            Phone = "3794000001",
            IsActive = true
        });
        var ana = await repository.CreateAsync(new Professional
        {
            Name = "Ana Lopez",
            Specialty = "Barberia",
            Phone = "3794000002",
            IsActive = false
        });

        Assert.Equal(24, zoe.Id.Length);

        var activeOnly = await repository.ListAsync(includeInactive: false);
        Assert.Single(activeOnly);
        Assert.Equal("Zoe Gomez", activeOnly[0].Name);

        var all = await repository.ListAsync(includeInactive: true);
        Assert.Equal(["Ana Lopez", "Zoe Gomez"], all.Select(x => x.Name));

        var updated = await repository.UpdateAsync(ana.Id, "Ana Maria Lopez", "Colorista", "3794000003");
        Assert.NotNull(updated);
        Assert.Equal("Ana Maria Lopez", updated.Name);
        Assert.False(updated.IsActive);

        var toggled = await repository.UpdateStatusAsync(ana.Id, true);
        Assert.NotNull(toggled);
        Assert.True(toggled.IsActive);

        Assert.Null(await repository.UpdateAsync("non-existent-id", "X", "Y", "Z"));
        Assert.Null(await repository.UpdateStatusAsync("non-existent-id", false));
    }

    [Fact]
    public async Task EfAvailabilityRepository_ProjectsSettingsServiceProfessionalAndBusyIntervals()
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var staffUser = await userRepository.CreateAsync(new User
        {
            Name = "Operator",
            Email = "operator@trycatchers.local",
            Phone = "3794000000",
            PasswordHash = "hash",
            Role = UserRoles.Operator,
            IsActive = true
        });

        var settings = BusinessSettingsDefaults.CreateEntity();
        dbContext.BusinessSettings.Add(settings);

        var category = new ServiceCategoryRecord { Id = IdGenerator.NewId(), Name = "Barberia" };
        var service = new ServiceRecord
        {
            Id = IdGenerator.NewId(),
            CategoryId = category.Id,
            Name = "Corte Clasico",
            Price = 15000m,
            DurationMinutes = 30,
            IsActive = true
        };
        var pro = new ProfessionalRecord
        {
            Id = IdGenerator.NewId(),
            Name = "Lucas",
            Specialty = "Barbero",
            Phone = "3794111111",
            IsActive = true
        };

        dbContext.ServiceCategories.Add(category);
        dbContext.Services.Add(service);
        dbContext.Professionals.Add(pro);

        var targetDate = new DateOnly(2026, 12, 18);
        dbContext.Appointments.AddRange(
            new AppointmentRecord
            {
                Id = IdGenerator.NewId(),
                ServiceId = service.Id,
                ServiceName = service.Name,
                ServicePrice = service.Price,
                ServiceDurationMinutes = service.DurationMinutes,
                ProfessionalId = pro.Id,
                ProfessionalName = pro.Name,
                ClientName = "Cliente Pendiente",
                ClientPhone = "3794100001",
                CreatedByUserId = staffUser.Id,
                Source = AppointmentSource.Staff,
                Date = targetDate,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(10, 30),
                Status = AppointmentStatus.Pending
            },
            new AppointmentRecord
            {
                Id = IdGenerator.NewId(),
                ServiceId = service.Id,
                ServiceName = service.Name,
                ServicePrice = service.Price,
                ServiceDurationMinutes = service.DurationMinutes,
                ProfessionalId = pro.Id,
                ProfessionalName = pro.Name,
                ClientName = "Cliente Completado",
                ClientPhone = "3794100002",
                CreatedByUserId = staffUser.Id,
                Source = AppointmentSource.Staff,
                Date = targetDate,
                StartTime = new TimeOnly(11, 0),
                EndTime = new TimeOnly(11, 30),
                Status = AppointmentStatus.Completed
            },
            new AppointmentRecord
            {
                Id = IdGenerator.NewId(),
                ServiceId = service.Id,
                ServiceName = service.Name,
                ServicePrice = service.Price,
                ServiceDurationMinutes = service.DurationMinutes,
                ProfessionalId = pro.Id,
                ProfessionalName = pro.Name,
                ClientName = "Cliente Cancelado",
                ClientPhone = "3794100003",
                CreatedByUserId = staffUser.Id,
                Source = AppointmentSource.Web,
                Date = targetDate,
                StartTime = new TimeOnly(12, 0),
                EndTime = new TimeOnly(12, 30),
                Status = AppointmentStatus.Cancelled
            });

        await dbContext.SaveChangesAsync();

        var availabilityRepository = scope.ServiceProvider.GetRequiredService<IAvailabilityRepository>();

        var proInfo = await availabilityRepository.GetProfessionalAsync(pro.Id);
        var svcInfo = await availabilityRepository.GetServiceAsync(service.Id);
        var scheduleInfo = await availabilityRepository.GetBusinessSettingsAsync();
        var busy = await availabilityRepository.GetBusyIntervalsAsync(pro.Id, targetDate);

        Assert.Equal((pro.Id, true), (proInfo!.Id, proInfo.IsActive));
        Assert.Equal((service.Id, 30, true), (svcInfo!.Id, svcInfo.DurationMinutes, svcInfo.IsActive));
        Assert.Equal(BusinessSettingsDefaults.Timezone, scheduleInfo!.Timezone);
        Assert.Equal(7, scheduleInfo.Schedule.Count);
        Assert.Equal(2, busy.Count);
        Assert.Contains(new TimeRange(new TimeOnly(10, 0), new TimeOnly(10, 30)), busy);
        Assert.Contains(new TimeRange(new TimeOnly(11, 0), new TimeOnly(11, 30)), busy);
    }
}
