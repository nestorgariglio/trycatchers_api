using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using TryCatchers.Api.Tests.Appointments;
using TryCatchers.Api.Tests.Auth;
using TryCatchers.Api.Tests.Availability;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Domain.Appointments;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Tests.Integration;

public class AppointmentsEndpointsTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";
    private const string Timezone = "America/Argentina/Buenos_Aires";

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

    private static WebApplicationFactory<Program> CreateFactory(
        InMemoryUserRepository userRepository,
        InMemoryAppointmentRepository appointmentRepository)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["MONGODB_URI"] = "mongodb://localhost:27017",
                    ["MONGODB_DATABASE"] = "trycatchers_test",
                    ["JWT_SECRET"] = TestJwtSecret,
                    ["JWT_EXPIRATION_MINUTES"] = "60",
                    ["CORS_ALLOWED_ORIGINS"] = "http://localhost:3000"
                });
            });
            builder.ConfigureServices(services =>
            {
                var infraHostedServices = services
                    .Where(d => d.ServiceType == typeof(IHostedService) &&
                                d.ImplementationType?.Assembly == typeof(JwtOptions).Assembly)
                    .ToList();

                foreach (var descriptor in infraHostedServices)
                {
                    services.Remove(descriptor);
                }

                services.RemoveAll<IUserRepository>();
                services.AddSingleton<IUserRepository>(userRepository);

                services.RemoveAll<IAppointmentRepository>();
                services.AddSingleton<IAppointmentRepository>(appointmentRepository);

                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(UtcNow));
            });
        });
    }

    private static async Task<(string Token, string UserId)> SeedAndLoginAsync(
        HttpClient client,
        InMemoryUserRepository userRepository,
        string email,
        string role)
    {
        var user = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = role + " User",
            Email = email,
            Phone = "3794000000",
            Role = role,
            IsActive = true
        };

        user.PasswordHash = new IdentityPasswordHasherService().HashPassword(user, "Password123!");
        await userRepository.SeedAsync(user);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "Password123!"
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var json = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        return (json.GetProperty("token").GetString()!, user.Id);
    }

    private static HttpRequestMessage AuthorizedPost(string path, string token, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(body);
        return request;
    }

    [Fact]
    public async Task CreateWebAppointment_ClientCreatesPendingWebAppointment_WithSnapshots()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var (token, userId) = await SeedAndLoginAsync(
            client,
            userRepository,
            "client@example.com",
            UserRoles.Client);

        using var request = AuthorizedPost("/api/appointments", token, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "09:00"
        });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-12-18", json.GetProperty("date").GetString());
        Assert.Equal("09:00", json.GetProperty("startTime").GetString());
        Assert.Equal("09:30", json.GetProperty("endTime").GetString());
        Assert.Equal("Web", json.GetProperty("source").GetString());
        Assert.Equal("Pending", json.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("paymentMethod").ValueKind);
        Assert.Equal(userId, json.GetProperty("createdByUserId").GetString());
        Assert.Equal(userId, json.GetProperty("client").GetProperty("userId").GetString());
        Assert.Equal("svc", json.GetProperty("service").GetProperty("id").GetString());
        Assert.Equal(5000m, json.GetProperty("service").GetProperty("price").GetDecimal());
        Assert.Single(appointmentRepository.Created);
    }

    [Fact]
    public async Task CreateWebAppointment_EnforcesClientOnlyPolicy()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var anonymous = await client.PostAsJsonAsync("/api/appointments", new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "09:00"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (operatorToken, _) = await SeedAndLoginAsync(
            client,
            userRepository,
            "operator@example.com",
            UserRoles.Operator);

        using var operatorRequest = AuthorizedPost("/api/appointments", operatorToken, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "09:00"
        });

        var operatorResponse = await client.SendAsync(operatorRequest);
        Assert.Equal(HttpStatusCode.Forbidden, operatorResponse.StatusCode);
        Assert.Empty(appointmentRepository.Created);
    }

    [Fact]
    public async Task CreateStaffAppointment_OperatorCreatesStaffAppointment_WithNullClientUserId()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var (token, operatorId) = await SeedAndLoginAsync(
            client,
            userRepository,
            "operator@example.com",
            UserRoles.Operator);

        using var request = AuthorizedPost("/api/appointments/staff", token, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "09:00",
            clientName = "  Juan Perez  ",
            clientPhone = " 3794555666 "
        });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Staff", json.GetProperty("source").GetString());
        Assert.Equal(operatorId, json.GetProperty("createdByUserId").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("client").GetProperty("userId").ValueKind);
        Assert.Equal("Juan Perez", json.GetProperty("client").GetProperty("name").GetString());
        Assert.Equal("3794555666", json.GetProperty("client").GetProperty("phone").GetString());
        Assert.Single(appointmentRepository.Created);
    }

    [Fact]
    public async Task CreateStaffAppointment_ClientIsForbidden_AndAdminIsAllowed()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var (clientToken, _) = await SeedAndLoginAsync(
            client,
            userRepository,
            "client@example.com",
            UserRoles.Client);

        using var clientRequest = AuthorizedPost("/api/appointments/staff", clientToken, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "09:00",
            clientName = "Juan Perez",
            clientPhone = "3794555666"
        });

        var clientResponse = await client.SendAsync(clientRequest);
        Assert.Equal(HttpStatusCode.Forbidden, clientResponse.StatusCode);

        var (adminToken, _) = await SeedAndLoginAsync(
            client,
            userRepository,
            "admin@example.com",
            UserRoles.Admin);

        using var adminRequest = AuthorizedPost("/api/appointments/staff", adminToken, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "10:00",
            clientName = "Juan Perez",
            clientPhone = "3794555666"
        });

        var adminResponse = await client.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.Created, adminResponse.StatusCode);
    }

    [Fact]
    public async Task CreateAppointment_WhenOverlapping_Returns409StandardEnvelope()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        appointmentRepository.BusyIntervals.Add(Range("09:15", "09:45"));
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var (token, _) = await SeedAndLoginAsync(
            client,
            userRepository,
            "client@example.com",
            UserRoles.Client);

        using var request = AuthorizedPost("/api/appointments", token, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "09:00"
        });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("APPOINTMENT_OVERLAP", json.GetProperty("code").GetString());
        Assert.Empty(appointmentRepository.Created);
    }

    [Fact]
    public async Task CreateAppointment_WhenOutsideShift_Returns400StandardEnvelope()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var (token, _) = await SeedAndLoginAsync(
            client,
            userRepository,
            "client@example.com",
            UserRoles.Client);

        using var request = AuthorizedPost("/api/appointments", token, new
        {
            professionalId = "pro",
            serviceId = "svc",
            date = "2026-12-18",
            startTime = "17:45"
        });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("OUTSIDE_BUSINESS_HOURS", json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateAppointment_WithInvalidBody_Returns400ValidationEnvelope()
    {
        var userRepository = new InMemoryUserRepository();
        var appointmentRepository = CreateRepository();
        await using var factory = CreateFactory(userRepository, appointmentRepository);
        var client = factory.CreateClient();

        var (token, _) = await SeedAndLoginAsync(
            client,
            userRepository,
            "client@example.com",
            UserRoles.Client);

        using var request = AuthorizedPost("/api/appointments", token, new
        {
            professionalId = "pro"
        });

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", json.GetProperty("code").GetString());
    }
}
