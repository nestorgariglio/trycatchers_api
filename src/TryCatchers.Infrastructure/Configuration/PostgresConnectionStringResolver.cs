using Microsoft.Extensions.Configuration;
using Npgsql;

namespace TryCatchers.Infrastructure.Configuration;

/// <summary>
/// Resolves and normalizes PostgreSQL connection strings from <c>DATABASE_URL</c> (URI or key-value)
/// or <c>ConnectionStrings:DefaultConnection</c> so Npgsql works uniformly with local Postgres and Neon.
/// </summary>
public static class PostgresConnectionStringResolver
{
    public static string? GetRawConnectionString(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var databaseUrl = configuration[PostgresOptions.DatabaseUrlKey];
        if (!string.IsNullOrWhiteSpace(databaseUrl))
        {
            return databaseUrl.Trim();
        }

        var defaultConnection = configuration.GetConnectionString(PostgresOptions.DefaultConnectionKey);
        return string.IsNullOrWhiteSpace(defaultConnection) ? null : defaultConnection.Trim();
    }

    public static string Resolve(IConfiguration configuration)
    {
        var raw = GetRawConnectionString(configuration);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string is required. Configure DATABASE_URL or ConnectionStrings:DefaultConnection.");
        }

        return Normalize(raw);
    }

    public static string Normalize(string rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new ArgumentException("PostgreSQL connection string cannot be empty.", nameof(rawConnectionString));
        }

        var trimmed = rawConnectionString.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            return ParseUri(trimmed).ConnectionString;
        }

        var builder = new NpgsqlConnectionStringBuilder(trimmed);
        ValidateRequiredFields(builder);
        return builder.ConnectionString;
    }

    private static NpgsqlConnectionStringBuilder ParseUri(string uriString)
    {
        if (!Uri.TryCreate(uriString, UriKind.Absolute, out var uri) ||
            (!string.Equals(uri.Scheme, "postgres", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(uri.Scheme, "postgresql", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException(
                "DATABASE_URL URI must use the 'postgres://' or 'postgresql://' scheme.",
                nameof(uriString));
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty;
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null;

        if (string.IsNullOrWhiteSpace(uri.Host) ||
            string.IsNullOrWhiteSpace(database) ||
            string.IsNullOrWhiteSpace(username))
        {
            throw new ArgumentException(
                "DATABASE_URL URI must include host, username, and database name.",
                nameof(uriString));
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = database,
            Username = username
        };

        if (password is not null)
        {
            builder.Password = password;
        }

        ApplyQueryParameters(uri.Query, builder);
        ValidateRequiredFields(builder);
        return builder;
    }

    private static void ApplyQueryParameters(string query, NpgsqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        var pairs = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in pairs)
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]).Trim().ToLowerInvariant();
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]).Trim() : string.Empty;

            switch (key)
            {
                case "sslmode":
                    builder.SslMode = ParseSslMode(value);
                    break;
                case "channel_binding":
                    builder.ChannelBinding = ParseChannelBinding(value);
                    break;
                case "options":
                    builder.Options = value;
                    break;
                case "application_name":
                    builder.ApplicationName = value;
                    break;
                case "connect_timeout":
                case "timeout":
                    if (int.TryParse(value, out var timeoutSeconds) && timeoutSeconds > 0)
                    {
                        builder.Timeout = timeoutSeconds;
                    }
                    break;
                case "pooling":
                    if (bool.TryParse(value, out var pooling))
                    {
                        builder.Pooling = pooling;
                    }
                    break;
            }
        }
    }

    private static SslMode ParseSslMode(string value) => value.ToLowerInvariant() switch
    {
        "disable" => SslMode.Disable,
        "allow" => SslMode.Allow,
        "prefer" => SslMode.Prefer,
        "require" => SslMode.Require,
        "verify-ca" => SslMode.VerifyCA,
        "verify-full" => SslMode.VerifyFull,
        _ => throw new ArgumentException($"Unsupported PostgreSQL sslmode '{value}'.", nameof(value))
    };

    private static ChannelBinding ParseChannelBinding(string value) => value.ToLowerInvariant() switch
    {
        "disable" => ChannelBinding.Disable,
        "prefer" => ChannelBinding.Prefer,
        "require" => ChannelBinding.Require,
        _ => throw new ArgumentException($"Unsupported PostgreSQL channel_binding '{value}'.", nameof(value))
    };

    private static void ValidateRequiredFields(NpgsqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.Host))
        {
            throw new ArgumentException("PostgreSQL connection string must specify a Host.", nameof(builder));
        }

        if (string.IsNullOrWhiteSpace(builder.Database))
        {
            throw new ArgumentException("PostgreSQL connection string must specify a Database.", nameof(builder));
        }
    }
}
