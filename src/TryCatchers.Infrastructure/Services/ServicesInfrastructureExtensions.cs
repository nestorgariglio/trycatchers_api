using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Infrastructure.Services;

public static class ServicesInfrastructureExtensions
{
    public static IServiceCollection AddServicesInfrastructure(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IServiceRepository, MongoServiceRepository>();

        return services;
    }
}
