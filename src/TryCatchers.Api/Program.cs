using Microsoft.AspNetCore.Cors.Infrastructure;
using TryCatchers.Api.Configuration;
using TryCatchers.Api.Exceptions;
using TryCatchers.Api.Health;
using TryCatchers.Api.Middleware;
using TryCatchers.Api.Repositories;
using TryCatchers.Api.Services;

DotEnvLoader.LoadFromDefaultLocations();

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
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

builder.Services.AddApiErrorHandling();
builder.Services.AddMongoDb();
builder.Services.AddScoped<IBusinessSettingsRepository, BusinessSettingsRepository>();
builder.Services.AddScoped<IBusinessSettingsService, BusinessSettingsService>();
builder.Services.AddSingleton<IMongoHealthChecker, MongoHealthChecker>();

var app = builder.Build();
app.MapControllers();
app.UseCors(CorsPolicyName);

if (app.Environment.IsDevelopment())
{    app.MapOpenApi();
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
