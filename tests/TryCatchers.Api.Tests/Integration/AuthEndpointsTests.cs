using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using TryCatchers.Api.Tests.Auth;
using TryCatchers.Application.Auth;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Domain.Users;
using TryCatchers.Infrastructure.Auth;

namespace TryCatchers.Api.Tests.Integration;

public class AuthEndpointsTests
{
    private const string TestJwtSecret = "test-super-secret-jwt-key-at-least-32-chars!";

    private static WebApplicationFactory<Program> CreateAuthFactory(InMemoryUserRepository repository)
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
                services.AddSingleton<IUserRepository>(repository);
            });
        });
    }

    [Fact]
    public async Task Register_CreatesClientAndIgnoresInjectedRoleAndIsActive()
    {
        var repository = new InMemoryUserRepository();
        await using var factory = CreateAuthFactory(repository);
        var client = factory.CreateClient();

        using var content = new StringContent("""
            {
              "name": "Lucia Perez",
              "email": "Lucia.Perez@Example.com",
              "phone": "3794112233",
              "password": "Password123!",
              "role": "Admin",
              "isActive": false
            }
            """, Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/auth/register", content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = json.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        var user = json.GetProperty("user");
        Assert.Equal("Lucia Perez", user.GetProperty("name").GetString());
        Assert.Equal("lucia.perez@example.com", user.GetProperty("email").GetString());
        Assert.Equal("3794112233", user.GetProperty("phone").GetString());
        Assert.Equal(UserRoles.Client, user.GetProperty("role").GetString());
        Assert.False(user.TryGetProperty("passwordHash", out _));

        var savedUser = await repository.GetByEmailAsync("lucia.perez@example.com");
        Assert.NotNull(savedUser);
        Assert.Equal(UserRoles.Client, savedUser.Role);
        Assert.True(savedUser.IsActive);
    }

    [Fact]
    public async Task Register_Returns409StandardEnvelope_WhenEmailAlreadyExists()
    {
        var repository = new InMemoryUserRepository();
        await repository.SeedAsync(new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Existing",
            Email = "dup@example.com",
            Phone = "3794000000",
            PasswordHash = "hash",
            Role = UserRoles.Client,
            IsActive = true
        });
        await using var factory = CreateAuthFactory(repository);
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Nuevo",
            email = "DUP@example.com",
            phone = "3794111111",
            password = "Password123!"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("EMAIL_ALREADY_EXISTS", json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Register_Returns400ValidationEnvelope_WhenPayloadIsInvalid()
    {
        var repository = new InMemoryUserRepository();
        await using var factory = CreateAuthFactory(repository);
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "A",
            email = "not-an-email",
            phone = "123",
            password = "short"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", json.GetProperty("code").GetString());
        var errors = json.GetProperty("details").GetProperty("errors");
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Login_Returns200ForActiveUser_AndRejectsInvalidOrDisabledAccounts()
    {
        var repository = new InMemoryUserRepository();
        var hasher = new IdentityPasswordHasherService();

        var admin = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Admin Seed",
            Email = "admin@trycatchers.local",
            Phone = null,
            Role = UserRoles.Admin,
            IsActive = true
        };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");
        await repository.SeedAsync(admin);

        var disabledOp = new User
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Name = "Disabled Op",
            Email = "op@trycatchers.local",
            Phone = "3794000001",
            Role = UserRoles.Operator,
            IsActive = false
        };
        disabledOp.PasswordHash = hasher.HashPassword(disabledOp, "OperatorPass123!");
        await repository.SeedAsync(disabledOp);

        await using var factory = CreateAuthFactory(repository);
        var client = factory.CreateClient();

        var okRes = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "admin@trycatchers.local",
            password = "AdminPass123!"
        });
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        var okJson = await okRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(UserRoles.Admin, okJson.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal(JsonValueKind.Null, okJson.GetProperty("user").GetProperty("phone").ValueKind);

        var badRes = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "admin@trycatchers.local",
            password = "WrongPassword!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, badRes.StatusCode);
        var badJson = await badRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INVALID_CREDENTIALS", badJson.GetProperty("code").GetString());

        var disabledRes = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "op@trycatchers.local",
            password = "OperatorPass123!"
        });
        Assert.Equal(HttpStatusCode.Forbidden, disabledRes.StatusCode);
        var disabledJson = await disabledRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ACCOUNT_DISABLED", disabledJson.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Me_EnforcesAuthentication_AndBlocksDeactivatedUserWithExistingValidToken()
    {
        var repository = new InMemoryUserRepository();
        await using var factory = CreateAuthFactory(repository);
        var client = factory.CreateClient();

        var unauthRes = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthRes.StatusCode);
        var unauthJson = await unauthRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("UNAUTHORIZED", unauthJson.GetProperty("code").GetString());

        var registerRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Carlos Ruiz",
            email = "carlos@example.com",
            phone = "3794555666",
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, registerRes.StatusCode);
        var registerJson = await registerRes.Content.ReadFromJsonAsync<JsonElement>();
        var token = registerJson.GetProperty("token").GetString()!;

        using var meReq1 = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meReq1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var meRes1 = await client.SendAsync(meReq1);

        Assert.Equal(HttpStatusCode.OK, meRes1.StatusCode);
        var meJson1 = await meRes1.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("carlos@example.com", meJson1.GetProperty("email").GetString());
        Assert.True(meJson1.GetProperty("isActive").GetBoolean());

        await repository.SetActiveAsync("carlos@example.com", false);

        using var meReq2 = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meReq2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var meRes2 = await client.SendAsync(meReq2);

        Assert.Equal(HttpStatusCode.Forbidden, meRes2.StatusCode);
        var meJson2 = await meRes2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ACCOUNT_DISABLED", meJson2.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AuthorizationPolicies_EnforceRbacRoles()
    {
        var repository = new InMemoryUserRepository();
        await using var factory = CreateAuthFactory(repository);
        using var scope = factory.Services.CreateScope();
        var authz = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var clientPrincipal = CreatePrincipal(UserRoles.Client);
        var operatorPrincipal = CreatePrincipal(UserRoles.Operator);
        var adminPrincipal = CreatePrincipal(UserRoles.Admin);

        Assert.False((await authz.AuthorizeAsync(clientPrincipal, AuthorizationPolicies.StaffOnly)).Succeeded);
        Assert.True((await authz.AuthorizeAsync(operatorPrincipal, AuthorizationPolicies.StaffOnly)).Succeeded);
        Assert.True((await authz.AuthorizeAsync(adminPrincipal, AuthorizationPolicies.StaffOnly)).Succeeded);

        Assert.False((await authz.AuthorizeAsync(operatorPrincipal, AuthorizationPolicies.AdminOnly)).Succeeded);
        Assert.True((await authz.AuthorizeAsync(adminPrincipal, AuthorizationPolicies.AdminOnly)).Succeeded);
    }

    [Fact]
    public async Task OpenApiDocument_ExposesAuthEndpoints()
    {
        var repository = new InMemoryUserRepository();
        await using var factory = CreateAuthFactory(repository);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var spec = await response.Content.ReadFromJsonAsync<JsonElement>();
        var paths = spec.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/auth/register", out _));
        Assert.True(paths.TryGetProperty("/api/auth/login", out _));
        Assert.True(paths.TryGetProperty("/api/auth/me", out _));
    }

    [Fact]
    public void Startup_FailsFast_WhenJwtSecretIsTooShort()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["MONGODB_URI"] = "mongodb://localhost:27017",
                    ["MONGODB_DATABASE"] = "trycatchers_test",
                    ["JWT_SECRET"] = "too-short"
                });
            });
        });

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    private static ClaimsPrincipal CreatePrincipal(string role) =>
        new(new ClaimsIdentity(
            [
                new Claim("sub", ObjectId.GenerateNewId().ToString()),
                new Claim("role", role)
            ],
            authenticationType: "Bearer",
            nameType: "sub",
            roleType: "role"));
}
