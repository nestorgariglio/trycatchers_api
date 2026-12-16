using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Auth.Services;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Application.Professionals.Services;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Application.ServiceCategories.Services;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Application.Services;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Application.BusinessSettings.Services;
namespace TryCatchers.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProfessionalService, ProfessionalService>();
        services.AddScoped<IServiceCategoryService, ServiceCategoryService>();
        services.AddScoped<IServiceService, ServiceService>();
        services.AddScoped<IBusinessSettingsService, BusinessSettingsService>();
        return services;
    }
}
