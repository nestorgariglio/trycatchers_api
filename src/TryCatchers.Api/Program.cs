using Microsoft.AspNetCore.Cors.Infrastructure;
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
using TryCatchers.Infrastructure.Mongo;
using TryCatchers.Infrastructure.Professionals;
using TryCatchers.Infrastructure.Seeding;
using TryCatchers.Infrastructure.BusinessSettings;
using TryCatchers.Infrastructure.ServiceCategories;
using TryCatchers.Infrastructure.Services;

DotEnvLoader.LoadFromDefaultLocations();

var builder = WebApplication.CreateBuilder(args);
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
builder.Services.AddMongoDb();
builder.Services.AddBusinessSettingsInfrastructure();
// Registered after AddMongoDb so index creation runs before the first seed write.
builder.Services.AddMongoIndexes();
builder.Services.AddSeeding();
builder.Services.AddAuthInfrastructure();
builder.Services.AddProfessionalsInfrastructure();
builder.Services.AddServiceCategoriesInfrastructure();
builder.Services.AddServicesInfrastructure();
builder.Services.AddAvailabilityInfrastructure();
builder.Services.AddAppointmentsInfrastructure();
builder.Services.AddApiAuth();
builder.Services.AddSingleton<IMongoHealthChecker, MongoHealthChecker>();

var app = builder.Build();
app.UseCors(CorsPolicyName);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "TryCatchers API v1");
    });
}
else
{
    app.UseHttpsRedirection();
}

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/health", async (IMongoHealthChecker healthChecker, CancellationToken cancellationToken) =>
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
