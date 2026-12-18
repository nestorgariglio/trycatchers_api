using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Infrastructure.ServiceCategories;

public static class ServiceCategoriesInfrastructureExtensions
{
    public static IServiceCollection AddServiceCategoriesInfrastructure(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IServiceCategoryRepository, MongoServiceCategoryRepository>();

        return services;
    }
}
