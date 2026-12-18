using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Health;
using TryCatchers.Api.Middleware;
using TryCatchers.Infrastructure.Configuration;
using TryCatchers.Infrastructure.Persistence;
using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Api.Tests.Integration;

public class ApiFoundationTests
{
    private static WebApplicationFactory<Program> CreateFactory(
        bool databaseHealthy = true,
        string environment = "Development")
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DATABASE_URL"] = "Host=localhost;Database=trycatchers_test;Username=postgres;Password=postgres",
                    ["JWT_SECRET"] = "test-super-secret-jwt-key-at-least-32-chars!",
                    ["JWT_EXPIRATION_MINUTES"] = "60",
                    ["CORS_ALLOWED_ORIGINS"] = "http://localhost:3000,https://trycatchers.example.com"
                });
            });
            builder.ConfigureServices(services =>
            {
                var connection = new SqliteConnection("Data Source=:memory:");
                connection.Open();
                services.AddSingleton(connection);

                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>((sp, options) =>
                    options.UseSqlite(sp.GetRequiredService<SqliteConnection>()));

                services.RemoveAll<IDatabaseHealthChecker>();
                services.AddSingleton<IDatabaseHealthChecker>(new StubDatabaseHealthChecker(databaseHealthy));
            });
        });
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsOkWithConnectedStatus_WhenDatabaseIsReachable()
    {
        await using var factory = CreateFactory(databaseHealthy: true);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", json.GetProperty("status").GetString());
        Assert.Equal("connected", json.GetProperty("database").GetString());
    }

    [Fact]
    public async Task HealthEndpoint_Returns503WithStandardErrorEnvelope_WhenDatabaseIsUnreachable()
    {
        await using var factory = CreateFactory(databaseHealthy: false);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DATABASE_UNAVAILABLE", json.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
        Assert.True(json.TryGetProperty("details", out _));
    }

    [Fact]
    public void PostgresAndIdentityServices_AreRegisteredAndResolveNeonConnectionUri()
    {
        using var factory = CreateFactory();
        using var scope = factory.Services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());

        var normalized = PostgresConnectionStringResolver.Normalize(
            "postgresql://neon_user:p%40ss%21@ep-cool-pooler.us-east-2.aws.neon.tech:5432/neondb?sslmode=require&channel_binding=require");

        var npgsqlBuilder = new NpgsqlConnectionStringBuilder(normalized);
        Assert.Equal("ep-cool-pooler.us-east-2.aws.neon.tech", npgsqlBuilder.Host);
        Assert.Equal(5432, npgsqlBuilder.Port);
        Assert.Equal("neondb", npgsqlBuilder.Database);
        Assert.Equal("neon_user", npgsqlBuilder.Username);
        Assert.Equal("p@ss!", npgsqlBuilder.Password);
        Assert.Equal(SslMode.Require, npgsqlBuilder.SslMode);
        Assert.Equal(ChannelBinding.Require, npgsqlBuilder.ChannelBinding);
    }

    [Fact]
    public async Task Cors_AllowsConfiguredOrigin_AndBlocksUnknownOrigin()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        using var allowedReq = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        allowedReq.Headers.Add("Origin", "http://localhost:3000");
        var allowedRes = await client.SendAsync(allowedReq);

        Assert.True(allowedRes.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedHeaders));
        Assert.Equal("http://localhost:3000", allowedHeaders.Single());

        using var blockedReq = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        blockedReq.Headers.Add("Origin", "https://unauthorized.example");
        var blockedRes = await client.SendAsync(blockedReq);

        Assert.False(blockedRes.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_HeaderIsPreservedOnErrorResponses()
    {
        await using var factory = CreateFactory(databaseHealthy: false);
        var client = factory.CreateClient();

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        req.Headers.Add("Origin", "http://localhost:3000");
        var res = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        Assert.True(res.Headers.TryGetValues("Access-Control-Allow-Origin", out var headers));
        Assert.Equal("http://localhost:3000", headers.Single());
    }

    [Fact]
    public void Startup_FailsFast_WhenPostgresConfigurationIsMissingOrMalformed()
    {
        foreach (var badUrl in new[]
        {
            "",
            "not-a-valid-postgres-uri",
            "postgres://localhost",
            "mysql://user:pass@localhost/db"
        })
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["DATABASE_URL"] = badUrl,
                        ["ConnectionStrings:DefaultConnection"] = "",
                        ["JWT_SECRET"] = "test-super-secret-jwt-key-at-least-32-chars!"
                    });
                });
            });

            Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
        }
    }

    [Fact]
    public async Task UnknownRoute_Returns404WithStandardErrorEnvelope()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/non-existent-route");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("NOT_FOUND", json.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
        Assert.True(json.TryGetProperty("details", out _));
    }

    [Fact]
    public async Task OpenApiAndSwaggerUi_AreAvailableInDevelopment_WithBearerScheme()
    {
        await using var factory = CreateFactory(environment: "Development");
        var client = factory.CreateClient();

        var openApiRes = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApiRes.StatusCode);

        var spec = await openApiRes.Content.ReadFromJsonAsync<JsonElement>();
        var schemes = spec.GetProperty("components").GetProperty("securitySchemes");
        Assert.True(schemes.TryGetProperty("Bearer", out var bearer));
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());

        var swaggerRes = await client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, swaggerRes.StatusCode);
    }

    [Fact]
    public async Task AuthSchemes_DefaultToJwtBearer_AndForwardedProtoAvoidsHttpsRedirectLoop()
    {
        await using var factory = CreateFactory(databaseHealthy: true, environment: "Production");
        using var scope = factory.Services.CreateScope();
        var schemeProvider = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>();
        Assert.Equal("Bearer", (await schemeProvider.GetDefaultAuthenticateSchemeAsync())?.Name);
        Assert.Equal("Bearer", (await schemeProvider.GetDefaultChallengeSchemeAsync())?.Name);

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        req.Headers.Add("X-Forwarded-Proto", "https");
        var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_FormatsApiExceptionAsStandardJson()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var env = new FakeHostEnvironment("Production");
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new ConflictException("APPOINTMENT_OVERLAP", "Schedule conflict.", new { slot = "10:00" }),
            NullLogger<GlobalExceptionMiddleware>.Instance,
            env);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var json = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        Assert.Equal("APPOINTMENT_OVERLAP", json.GetProperty("code").GetString());
        Assert.Equal("Schedule conflict.", json.GetProperty("message").GetString());
        Assert.Equal("10:00", json.GetProperty("details").GetProperty("slot").GetString());
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_HidesInternalDetailsInProduction_OnUnhandledException()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var env = new FakeHostEnvironment("Production");
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("sensitive-internal-detail"),
            NullLogger<GlobalExceptionMiddleware>.Instance,
            env);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var raw = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.DoesNotContain("sensitive-internal-detail", raw);

        var json = JsonSerializer.Deserialize<JsonElement>(raw);
        Assert.Equal("INTERNAL_SERVER_ERROR", json.GetProperty("code").GetString());
        Assert.True(json.TryGetProperty("details", out _));
    }

    [Fact]
    public async Task ValidationProblemResult_WritesStandardErrorEnvelopeViaProblemDetailsService()
    {
        await using var factory = CreateFactory();
        using var scope = factory.Services.CreateScope();

        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };
        context.Response.Body = new MemoryStream();

        var validationResult = Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["StartTime"] = ["Invalid time format."]
        });

        await validationResult.ExecuteAsync(context);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.StartsWith("application/json", context.Response.ContentType, StringComparison.OrdinalIgnoreCase);

        context.Response.Body.Position = 0;
        var json = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        Assert.Equal("VALIDATION_ERROR", json.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
        var errors = json.GetProperty("details").GetProperty("errors");
        Assert.Equal("Invalid time format.", errors.GetProperty("startTime")[0].GetString());
    }

    [Fact]
    public void ApiBehaviorOptions_FormatsInvalidModelStateAsStandardErrorEnvelope()
    {
        using var factory = CreateFactory();
        var apiBehavior = factory.Services.GetRequiredService<IOptions<ApiBehaviorOptions>>().Value;

        Assert.NotNull(apiBehavior.InvalidModelStateResponseFactory);

        var modelState = new ModelStateDictionary();
        modelState.AddModelError("ClientEmail", "Email is required.");

        var actionContext = new ActionContext(
            new DefaultHttpContext { RequestServices = factory.Services },
            new RouteData(),
            new ActionDescriptor(),
            modelState);

        var result = apiBehavior.InvalidModelStateResponseFactory(actionContext);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var envelope = Assert.IsType<ApiErrorResponse>(badRequest.Value);

        Assert.Equal("VALIDATION_ERROR", envelope.Code);
        Assert.False(string.IsNullOrWhiteSpace(envelope.Message));

        var serialized = JsonSerializer.SerializeToElement(
            envelope,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var errors = serialized.GetProperty("details").GetProperty("errors");
        Assert.Equal("Email is required.", errors.GetProperty("clientEmail")[0].GetString());
    }

    private sealed class StubDatabaseHealthChecker(bool healthy) : IDatabaseHealthChecker
    {
        public Task<bool> PingAsync(CancellationToken cancellationToken = default) => Task.FromResult(healthy);
    }

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "TryCatchers.Api.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
