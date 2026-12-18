using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Appointments.Services;
using TryCatchers.Application.Auth.Interfaces;
using TryCatchers.Application.Auth.Services;
using TryCatchers.Application.Availability.Interfaces;
using TryCatchers.Application.Availability.Services;
using TryCatchers.Application.Professionals.Interfaces;
using TryCatchers.Application.Professionals.Services;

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
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        return services;
    }
}
