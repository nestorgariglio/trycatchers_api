using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Infrastructure.Professionals;

public static class ProfessionalsInfrastructureExtensions
{
    public static IServiceCollection AddProfessionalsInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IProfessionalRepository, MongoProfessionalRepository>();
        return services;
    }
}
