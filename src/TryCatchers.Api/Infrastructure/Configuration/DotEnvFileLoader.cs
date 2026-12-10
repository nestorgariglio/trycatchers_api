namespace TryCatchers.Api.Infrastructure.Configuration;

/// <summary>
/// Loads a git-ignored <c>.env</c> file into the configuration system for local development.
/// The source is registered with the lowest precedence, so real environment variables and
/// appsettings files always win over the file.
/// </summary>
public static class DotEnvFileLoader
{
    private const string FileName = ".env";

    public static IConfigurationBuilder AddDotEnvFile(this IConfigurationBuilder builder, string? directory = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var path = ResolvePath(directory);
        if (path is null)
        {
            return builder;
        }

        builder.Sources.Insert(0, new DotEnvConfigurationSource(path));
        return builder;
    }

    internal static string? ResolvePath(string? directory)
    {
        var current = new DirectoryInfo(directory ?? Directory.GetCurrentDirectory());

        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, FileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }

    private sealed class DotEnvConfigurationSource(string path) : IConfigurationSource
    {
        public IConfigurationProvider Build(IConfigurationBuilder builder) => new DotEnvConfigurationProvider(path);
    }

    private sealed class DotEnvConfigurationProvider(string path) : ConfigurationProvider
    {
        public override void Load()
        {
            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length is 0 || line.StartsWith('#'))
                {
                    continue;
                }

                var separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                var key = line[..separator].Trim();
                if (key.StartsWith("export ", StringComparison.Ordinal))
                {
                    key = key["export ".Length..].Trim();
                }

                var value = line[(separator + 1)..].Trim();
                if (value.Length >= 2 && ((value[0] is '"' && value[^1] is '"') || (value[0] is '\'' && value[^1] is '\'')))
                {
                    value = value[1..^1];
                }

                Data[key] = value;
            }
        }
    }
}
