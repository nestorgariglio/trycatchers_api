using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TryCatchers.Api.Tests.Availability;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Domain.Appointments;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Tests.Integration;

public class AvailabilityEndpointsTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";
    private const string Timezone = "America/Argentina/Buenos_Aires";

    private static TimeRange Range(string start, string end) =>
        new(
            TimeOnly.ParseExact(start, "HH:mm", CultureInfo.InvariantCulture),
            TimeOnly.ParseExact(end, "HH:mm", CultureInfo.InvariantCulture));

    private static InMemoryAvailabilityRepository CreateRepository()
    {
        var schedule = new List<BusinessScheduleDay>();

        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var isOpen = day is DayOfWeek.Monday or DayOfWeek.Tuesday or DayOfWeek.Wednesday or
                DayOfWeek.Thursday or DayOfWeek.Friday;
            schedule.Add(new BusinessScheduleDay(
                (int)day,
                isOpen,
                isOpen ? [Range("09:00", "18:00")] : []));
        }

        return new InMemoryAvailabilityRepository
        {
            Professional = new ProfessionalAvailability("507f1f77bcf86cd799439011", true),
            Service = new ServiceAvailability("507f1f77bcf86cd799439012", 30, true),
            BusinessSettings = new BusinessScheduleInfo(Timezone, schedule)
        };
    }

    // 2026-12-16 13:00 UTC is 10:00 in Buenos Aires.
    private static readonly DateTime UtcNow = new(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc);

    private static WebApplicationFactory<Program> CreateFactory(InMemoryAvailabilityRepository repository)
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

                services.RemoveAll<IAvailabilityRepository>();
                services.AddSingleton<IAvailabilityRepository>(repository);

                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(UtcNow));
            });
        });
    }

    [Fact]
    public async Task GetAvailability_Public_ReturnsAvailableSlotsWithContractFields()
    {
        var repository = CreateRepository();
        await using var factory = CreateFactory(repository);
        var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=2026-12-18");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-12-18", json.GetProperty("date").GetString());
        Assert.Equal("507f1f77bcf86cd799439011", json.GetProperty("professionalId").GetString());
        Assert.Equal("507f1f77bcf86cd799439012", json.GetProperty("serviceId").GetString());
        Assert.Equal(30, json.GetProperty("durationMinutes").GetInt32());

        var slots = json.GetProperty("availableSlots").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Equal("09:00", slots[0]);
        Assert.Equal("17:30", slots[^1]);
        Assert.DoesNotContain("17:35", slots);
    }

    [Fact]
    public async Task GetAvailability_PastDateOrClosedDay_ReturnsEmptySlots()
    {
        var repository = CreateRepository();
        await using var factory = CreateFactory(repository);
        var client = factory.CreateClient();

        var past = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=2026-12-15");
        Assert.Equal(HttpStatusCode.OK, past.StatusCode);
        var pastJson = await past.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(pastJson.GetProperty("availableSlots").EnumerateArray());

        var sunday = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=2026-12-20");
        Assert.Equal(HttpStatusCode.OK, sunday.StatusCode);
        var sundayJson = await sunday.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(sundayJson.GetProperty("availableSlots").EnumerateArray());
        Assert.Equal(0, repository.BusyQueryCount);
    }

    [Fact]
    public async Task GetAvailability_MissingOrInvalidQuery_Returns400WithStandardEnvelope()
    {
        var repository = CreateRepository();
        await using var factory = CreateFactory(repository);
        var client = factory.CreateClient();

        var missing = await client.GetAsync("/api/availability");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var missingJson = await missing.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", missingJson.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(missingJson.GetProperty("message").GetString()));

        var badDate = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=18-12-2026");
        Assert.Equal(HttpStatusCode.BadRequest, badDate.StatusCode);
        var badDateJson = await badDate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", badDateJson.GetProperty("code").GetString());
    }

    [Fact]
    public async Task GetAvailability_UnknownOrInactiveProfessionalOrService_Returns404()
    {
        var repository = CreateRepository();
        await using var factory = CreateFactory(repository);
        var client = factory.CreateClient();

        repository.Professional = null;
        var missingPro = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=2026-12-18");
        Assert.Equal(HttpStatusCode.NotFound, missingPro.StatusCode);
        var missingProJson = await missingPro.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("PROFESSIONAL_NOT_FOUND", missingProJson.GetProperty("code").GetString());

        repository.Professional = new ProfessionalAvailability("507f1f77bcf86cd799439011", false);
        var inactivePro = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=2026-12-18");
        Assert.Equal(HttpStatusCode.NotFound, inactivePro.StatusCode);

        repository.Professional = new ProfessionalAvailability("507f1f77bcf86cd799439011", true);
        repository.Service = null;
        var missingService = await client.GetAsync(
            "/api/availability?professionalId=507f1f77bcf86cd799439011&serviceId=507f1f77bcf86cd799439012&date=2026-12-18");
        Assert.Equal(HttpStatusCode.NotFound, missingService.StatusCode);
        var missingServiceJson = await missingService.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SERVICE_NOT_FOUND", missingServiceJson.GetProperty("code").GetString());
    }
}
