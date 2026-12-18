using TryCatchers.Application.Health;
using TryCatchers.Infrastructure.Persistence;

namespace TryCatchers.Infrastructure.Health;

public sealed class PostgresHealthChecker(ApplicationDbContext dbContext) : IDatabaseHealthChecker
{
    public Task<bool> PingAsync(CancellationToken cancellationToken = default) =>
        dbContext.Database.CanConnectAsync(cancellationToken);
}
