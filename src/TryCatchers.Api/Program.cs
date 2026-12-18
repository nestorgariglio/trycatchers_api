using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using TryCatchers.Api.Configuration;
using TryCatchers.Api.Middleware;
using TryCatchers.Application;
using TryCatchers.Application.Exceptions;
using TryCatchers.Application.Health;
using TryCatchers.Infrastructure.Appointments;
using TryCatchers.Infrastructure.Auth;
using TryCatchers.Infrastructure.Availability;
using TryCatchers.Infrastructure.Configuration;
using TryCatchers.Infrastructure.Health;
using TryCatchers.Infrastructure.Professionals;
using TryCatchers.Infrastructure.Seeding;
using TryCatchers.Infrastructure.BusinessSettings;

DotEnvLoader.LoadFromDefaultLocations();

var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port &&
    int.TryParse(port, out _))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

const string CorsPolicyName = "FrontendCors";

builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>()
    .Configure<IConfiguration, IHostEnvironment>((corsOptions, config, env) =>
    {
        var allowedOriginsRaw = config["CORS_ALLOWED_ORIGINS"];
        var allowedOrigins = string.IsNullOrWhiteSpace(allowedOriginsRaw)
            ? (env.IsDevelopment() ? ["http://localhost:3000"] : Array.Empty<string>())
            : allowedOriginsRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        corsOptions.AddPolicy(CorsPolicyName, policy =>
        {
            if (allowedOrigins.Length > 0)
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod();
            }
        });
    });

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

builder.Services.AddControllers();
builder.Services.AddApiErrorHandling();
builder.Services.AddApplication();
builder.Services.AddPostgresDb();
builder.Services.AddBusinessSettingsInfrastructure();
builder.Services.AddAuthInfrastructure();
builder.Services.AddSeeding();
builder.Services.AddProfessionalsInfrastructure();
builder.Services.AddAvailabilityInfrastructure();
builder.Services.AddAppointmentsInfrastructure();
builder.Services.AddApiAuth();
builder.Services.AddScoped<IDatabaseHealthChecker, PostgresHealthChecker>();

var app = builder.Build();

var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownIPNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

app.UseCors(CorsPolicyName);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "TryCatchers API v1");
    });
}
else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PORT")))
{
    app.UseHttpsRedirection();
}

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/health", async (IDatabaseHealthChecker healthChecker, CancellationToken cancellationToken) =>
{
    var isConnected = await healthChecker.PingAsync(cancellationToken);
    if (!isConnected)
    {
        throw new ApiException(
            StatusCodes.Status503ServiceUnavailable,
            "DATABASE_UNAVAILABLE",
            "Database connection check failed.",
            new { status = "degraded", database = "unreachable" });
    }

    return Results.Ok(new { status = "ok", database = "connected" });
})
.WithName("HealthCheck");

app.Run();

public partial class Program;
