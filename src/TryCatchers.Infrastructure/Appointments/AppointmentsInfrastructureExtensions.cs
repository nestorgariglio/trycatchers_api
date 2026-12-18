using Microsoft.Extensions.DependencyInjection;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Infrastructure.Repositories;

namespace TryCatchers.Infrastructure.Appointments;

public static class AppointmentsInfrastructureExtensions
{
    public static IServiceCollection AddAppointmentsInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IAppointmentRepository, MongoAppointmentRepository>();
        return services;
    }
}
