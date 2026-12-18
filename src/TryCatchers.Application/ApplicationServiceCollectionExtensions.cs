using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Appointments.Services;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Auth.Services;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Application.Availability.Services;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Application.Professionals.Services;
using TryCatchers.Application.ServiceCategories.Interfaces;
using TryCatchers.Application.ServiceCategories.Services;
using TryCatchers.Application.Services.Interfaces;
using TryCatchers.Application.Services.Services;
using TryCatchers.Application.BusinessSettings.Interfaces;
using TryCatchers.Application.BusinessSettings.Services;
namespace TryCatchers.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IAppointmentBookingLock, KeyedAppointmentBookingLock>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProfessionalService, ProfessionalService>();
        services.AddScoped<IServiceCategoryService, ServiceCategoryService>();
        services.AddScoped<IServiceService, ServiceService>();
        services.AddScoped<IBusinessSettingsService, BusinessSettingsService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        return services;
    }
}