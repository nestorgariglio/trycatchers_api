using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Health;
using TryCatchers.Api.Middleware;

namespace TryCatchers.Api.Tests.Integration;

public class ApiFoundationTests
{
    private static WebApplicationFactory<Program> CreateFactory(
        bool mongoHealthy = true,
        string environment = "Development")
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["MONGODB_URI"] = "mongodb://localhost:27017",
                    ["MONGODB_DATABASE"] = "trycatchers_test",
                    ["JWT_SECRET"] = "test-super-secret-jwt-key-at-least-32-chars!",
                    ["JWT_EXPIRATION_MINUTES"] = "60",
                    ["CORS_ALLOWED_ORIGINS"] = "http://localhost:3000,https://trycatchers.example.com"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IMongoHealthChecker>();
                services.AddSingleton<IMongoHealthChecker>(new StubMongoHealthChecker(mongoHealthy));
            });
        });
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsOkWithConnectedStatus_WhenMongoIsReachable()
    {
        await using var factory = CreateFactory(mongoHealthy: true);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", json.GetProperty("status").GetString());
        Assert.Equal("connected", json.GetProperty("database").GetString());
    }

    [Fact]
    public async Task HealthEndpoint_Returns503WithStandardErrorEnvelope_WhenMongoIsUnreachable()
    {
        await using var factory = CreateFactory(mongoHealthy: false);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DATABASE_UNAVAILABLE", json.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("message").GetString()));
        Assert.True(json.TryGetProperty("details", out _));
    }

    [Fact]
    public void MongoServices_AreRegisteredAsSingletons()
    {
        using var factory = CreateFactory();
        using var scope1 = factory.Services.CreateScope();
        using var scope2 = factory.Services.CreateScope();

        var client1 = scope1.ServiceProvider.GetRequiredService<IMongoClient>();
        var client2 = scope2.ServiceProvider.GetRequiredService<IMongoClient>();
        var db1 = scope1.ServiceProvider.GetRequiredService<IMongoDatabase>();
        var db2 = scope2.ServiceProvider.GetRequiredService<IMongoDatabase>();

        Assert.Same(client1, client2);
        Assert.Same(db1, db2);
        Assert.Equal("trycatchers_test", db1.DatabaseNamespace.DatabaseName);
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
        await using var factory = CreateFactory(mongoHealthy: false);
        var client = factory.CreateClient();

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        req.Headers.Add("Origin", "http://localhost:3000");
        var res = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        Assert.True(res.Headers.TryGetValues("Access-Control-Allow-Origin", out var headers));
        Assert.Equal("http://localhost:3000", headers.Single());
    }

    [Fact]
    public void Startup_FailsFast_WhenMongoConfigurationIsMissingOrMalformed()
    {
        using var missingFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["MONGODB_URI"] = "",
                    ["MONGODB_DATABASE"] = ""
                });
            });
        });

        Assert.Throws<OptionsValidationException>(() => missingFactory.CreateClient());

        using var malformedFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["MONGODB_URI"] = "not-a-valid-mongo-uri",
                    ["MONGODB_DATABASE"] = "trycatchers_test"
                });
            });
        });

        Assert.Throws<OptionsValidationException>(() => malformedFactory.CreateClient());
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

    private sealed class StubMongoHealthChecker(bool healthy) : IMongoHealthChecker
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
