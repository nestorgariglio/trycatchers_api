namespace TryCatchers.Application.Health;

/// <summary>
/// Verifies connectivity to the configured PostgreSQL database.
/// </summary>
public interface IDatabaseHealthChecker
{
    Task<bool> PingAsync(CancellationToken cancellationToken = default);
}
