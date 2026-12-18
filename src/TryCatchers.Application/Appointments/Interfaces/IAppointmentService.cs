using TryCatchers.Application.Appointments.DTOs;

namespace TryCatchers.Application.Appointments.Interfaces;

public interface IAppointmentService
{
    Task<AppointmentResponse> CreateWebAsync(
        string currentUserId,
        CreateAppointmentRequest request,
        CancellationToken cancellationToken = default);

    Task<AppointmentResponse> CreateStaffAsync(
        string currentUserId,
        CreateStaffAppointmentRequest request,
        CancellationToken cancellationToken = default);

    Task<AppointmentResponse> CompleteAsync(
        string currentUserId,
        string appointmentId,
        CompleteAppointmentRequest request,
        CancellationToken cancellationToken = default);

    Task<AppointmentResponse> CancelAsync(
        string currentUserId,
        string appointmentId,
        CancellationToken cancellationToken = default);
}
