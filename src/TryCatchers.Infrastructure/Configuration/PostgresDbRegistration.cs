using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Infrastructure.Configuration;

/// <summary>
/// Registers PostgreSQL configuration validation and <see cref="ApplicationDbContext"/> using Npgsql.
/// </summary>
public static class PostgresDbRegistration
{
    public static IServiceCollection AddPostgresDb(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<PostgresOptions>()
            .Configure<IConfiguration>((options, configuration) =>
            {
                var raw = PostgresConnectionStringResolver.GetRawConnectionString(configuration);
                options.ConnectionString = raw ?? string.Empty;
            });

        services.AddSingleton<IValidateOptions<PostgresOptions>, PostgresOptionsValidator>();
        services.AddOptionsWithValidateOnStart<PostgresOptions>();

        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
        {
            var pgOptions = serviceProvider.GetRequiredService<IOptions<PostgresOptions>>().Value;
            var normalized = PostgresConnectionStringResolver.Normalize(pgOptions.ConnectionString);

            options.UseNpgsql(normalized, npgsql =>
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName));
        });

        return services;
    }

    private sealed class PostgresOptionsValidator : IValidateOptions<PostgresOptions>
    {
        public ValidateOptionsResult Validate(string? name, PostgresOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.ConnectionString))
            {
                return ValidateOptionsResult.Fail(
                    $"Missing PostgreSQL configuration: set '{PostgresOptions.DatabaseUrlKey}' or 'ConnectionStrings:{PostgresOptions.DefaultConnectionKey}'.");
            }

            try
            {
                _ = PostgresConnectionStringResolver.Normalize(options.ConnectionString);
                return ValidateOptionsResult.Success;
            }
            catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
            {
                return ValidateOptionsResult.Fail(
                    $"Invalid PostgreSQL connection string: {exception.Message}");
            }
        }
    }
}
