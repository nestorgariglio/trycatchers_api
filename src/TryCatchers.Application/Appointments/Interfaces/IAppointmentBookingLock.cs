namespace TryCatchers.Application.Appointments.Interfaces;

/// <summary>
/// RN-02: serializes the availability check and the insert for the same
/// (professionalId, date) pair so two simultaneous requests cannot double-book.
/// </summary>
public interface IAppointmentBookingLock
{
    Task<IAsyncDisposable> AcquireAsync(
        string professionalId, DateOnly date, CancellationToken cancellationToken = default);
}
