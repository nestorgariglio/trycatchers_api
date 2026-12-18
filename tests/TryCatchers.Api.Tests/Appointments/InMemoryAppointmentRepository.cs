using MongoDB.Bson;
using TryCatchers.Application.Appointments.DTOs;
using TryCatchers.Application.Appointments.Interfaces;
using TryCatchers.Application.Availability.DTOs;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Appointments;

internal sealed class InMemoryAppointmentRepository : IAppointmentRepository
{
    public AppointmentProfessionalInfo? Professional { get; set; } = new("pro", "Lucas", true);

    public AppointmentServiceInfo? Service { get; set; } = new("svc", "Corte", 30, 5000m, true);

    public BusinessScheduleInfo? BusinessSettings { get; set; }

    public List<TimeRange> BusyIntervals { get; } = [];

    public List<Appointment> Created { get; } = [];

    public int BusyQueryCount { get; private set; }

    public Task<AppointmentProfessionalInfo?> GetProfessionalAsync(
        string professionalId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Professional);

    public Task<AppointmentServiceInfo?> GetServiceAsync(
        string serviceId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Service);

    public Task<BusinessScheduleInfo?> GetBusinessSettingsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(BusinessSettings);

    public Task<IReadOnlyList<TimeRange>> GetBusyIntervalsAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        BusyQueryCount++;
        return Task.FromResult<IReadOnlyList<TimeRange>>(BusyIntervals.ToList());
    }

    public Task<Appointment> CreateAsync(
        Appointment appointment,
        CancellationToken cancellationToken = default)
    {
        appointment.Id = ObjectId.GenerateNewId().ToString();
        Created.Add(appointment);
        return Task.FromResult(appointment);
    }
}
