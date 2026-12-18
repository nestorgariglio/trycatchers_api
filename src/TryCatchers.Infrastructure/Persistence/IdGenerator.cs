namespace TryCatchers.Infrastructure.Persistence;

internal static class IdGenerator
{
    public static string NewId() => Guid.NewGuid().ToString("N")[..24];
}
