using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Auth.Services;

namespace TryCatchers.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}
