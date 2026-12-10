using TryCatchers.Api.Infrastructure.Configuration;
using TryCatchers.Api.Infrastructure.Mongo;
using TryCatchers.Api.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddDotEnvFile();
}

builder.Services.AddOpenApi();
builder.Services.AddMongo(builder.Configuration);
// Registered after AddMongo so index creation runs before the first users write.
builder.Services.AddAdminSeed();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }))
    .WithName("HealthCheck");

app.Run();
