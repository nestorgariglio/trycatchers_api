using TryCatchers.Api.Infrastructure.Configuration;
using TryCatchers.Api.Infrastructure.Mongo;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddDotEnvFile();
}

builder.Services.AddOpenApi();
builder.Services.AddMongo(builder.Configuration);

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
