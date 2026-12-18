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
using TryCatchers.Api.Tests.Auth;
using TryCatchers.Api.Tests.Services;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Domain.Services;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Tests.Integration;

public class ServicesEndpointsTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";

    private static WebApplicationFactory<Program> CreateFactory(
        InMemoryUserRepository userRepository,
        InMemoryServiceRepository serviceRepository)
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
                    services.Remove(descriptor);

                services.RemoveAll<IUserRepository>();
                services.AddSingleton<IUserRepository>(userRepository);

                services.RemoveAll<IServiceRepository>();
                services.AddSingleton<IServiceRepository>(serviceRepository);
            });
        });
    }

    private static async Task<string> SeedAndLoginAsync(
        HttpClient client,
        InMemoryUserRepository userRepository,
        string email,
        string role)
    {
        var hasher = new IdentityPasswordHasherService();
        var user = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = role + " User",
            Email = email,
            Phone = "3794000000",
            Role = role,
            IsActive = true
        };

        user.PasswordHash = hasher.HashPassword(user, "Password123!");
        await userRepository.SeedAsync(user);

        var loginRes = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "Password123!"
        });

        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var json = await loginRes.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task GetServices_PublicReturnsActiveOnly_AndIncludeInactiveRequiresAdmin()
    {
        var userRepo = new InMemoryUserRepository();
        var serviceRepo = new InMemoryServiceRepository();

        await serviceRepo.SeedAsync(new Service
        {
            Id = ObjectId.GenerateNewId().ToString(),
            CategoryId = ObjectId.GenerateNewId().ToString(),
            Name = "Corte de cabello",
            Description = "Corte tradicional",
            DurationMinutes = 30,
            Price = 5000,
            IsActive = true
        });

        await serviceRepo.SeedAsync(new Service
        {
            Id = ObjectId.GenerateNewId().ToString(),
            CategoryId = ObjectId.GenerateNewId().ToString(),
            Name = "Servicio inactivo",
            Description = "Servicio de prueba",
            DurationMinutes = 45,
            Price = 7000,
            IsActive = false
        });

        await using var factory = CreateFactory(userRepo, serviceRepo);
        var client = factory.CreateClient();

        var publicRes = await client.GetAsync("/api/services");
        Assert.Equal(HttpStatusCode.OK, publicRes.StatusCode);

        var publicList = await publicRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, publicList.GetArrayLength());
        Assert.Equal("Corte de cabello", publicList[0].GetProperty("name").GetString());

        var anonInactiveRes = await client.GetAsync("/api/services?includeInactive=true");
        Assert.Equal(HttpStatusCode.Unauthorized, anonInactiveRes.StatusCode);

        var clientToken = await SeedAndLoginAsync(
            client, userRepo, "client@example.com", UserRoles.Client);

        var opToken = await SeedAndLoginAsync(
            client, userRepo, "operator@example.com", UserRoles.Operator);

        var adminToken = await SeedAndLoginAsync(
            client, userRepo, "admin@example.com", UserRoles.Admin);

        foreach (var token in new[] { clientToken, opToken })
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, "/api/services?includeInactive=true");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);

            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        using var adminRequest = new HttpRequestMessage(
            HttpMethod.Get, "/api/services?includeInactive=true");

        adminRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", adminToken);

        var adminResponse = await client.SendAsync(adminRequest);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);

        var allServices = await adminResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, allServices.GetArrayLength());
    }
}