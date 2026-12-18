using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Infrastructure.Availability;

public static class AvailabilityInfrastructureExtensions
{
    public static IServiceCollection AddAvailabilityInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IAvailabilityRepository, MongoAvailabilityRepository>();
        return services;
    }
}
