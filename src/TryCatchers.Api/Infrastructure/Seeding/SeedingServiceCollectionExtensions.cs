namespace TryCatchers.Api.Infrastructure.Seeding;

public static class SeedingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the initial Admin seed. Must be called after <c>AddMongo</c> so the index
    /// hosted service runs first and the unique index on <c>users.email</c> exists.
    /// </summary>
    public static IServiceCollection AddAdminSeed(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHostedService<AdminSeederHostedService>();
        return services;
    }
}
