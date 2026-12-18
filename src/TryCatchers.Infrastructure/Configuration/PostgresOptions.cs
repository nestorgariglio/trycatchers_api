namespace TryCatchers.Infrastructure.Configuration;

/// <summary>
/// Validated PostgreSQL connection settings resolved from <c>DATABASE_URL</c> or
/// <c>ConnectionStrings:DefaultConnection</c>.
/// </summary>
public sealed class PostgresOptions
{
    public const string DatabaseUrlKey = "DATABASE_URL";
    public const string DefaultConnectionKey = "DefaultConnection";

    public string ConnectionString { get; set; } = string.Empty;
}
