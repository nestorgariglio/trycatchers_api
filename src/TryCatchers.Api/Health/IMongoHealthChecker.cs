namespace TryCatchers.Api.Health;

/// <summary>
/// Verifies connectivity to the configured MongoDB deployment.
/// </summary>
public interface IMongoHealthChecker
{
    Task<bool> PingAsync(CancellationToken cancellationToken = default);
}
