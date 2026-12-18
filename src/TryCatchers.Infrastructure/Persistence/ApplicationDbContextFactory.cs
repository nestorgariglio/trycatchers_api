using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TryCatchers.Infrastructure.Configuration;

namespace TryCatchers.Infrastructure.Persistence;

public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    private const string DesignTimeFallback =
        "Host=localhost;Database=trycatchers_design;Username=postgres;Password=postgres";

    public ApplicationDbContext CreateDbContext(string[] args)
    {
        DotEnvLoader.LoadFromDefaultLocations();

        var raw = Environment.GetEnvironmentVariable(PostgresOptions.DatabaseUrlKey)
            ?? Environment.GetEnvironmentVariable($"ConnectionStrings__{PostgresOptions.DefaultConnectionKey}");

        var connectionString = string.IsNullOrWhiteSpace(raw)
            ? DesignTimeFallback
            : PostgresConnectionStringResolver.Normalize(raw);

        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName));

        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
