using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.BusinessSettings.Interfaces;

namespace TryCatchers.Infrastructure.BusinessSettings;

public static class BusinessSettingsInfrastructureExtensions
{
    public static IServiceCollection AddBusinessSettingsInfrastructure(
        this IServiceCollection services)
    {
        services.AddScoped<IBusinessSettingsRepository, EfBusinessSettingsRepository>();

        return services;
    }
}

