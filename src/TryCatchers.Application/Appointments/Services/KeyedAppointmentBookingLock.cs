using System.Collections.Concurrent;
using TryCatchers.Application.Appointments.Interfaces;

namespace TryCatchers.Application.Appointments.Services;

/// <summary>
/// In-process mutual exclusion keyed by (professionalId, date). It covers the current
/// single-instance deployment; a multi-instance deployment would need an Atlas transaction
/// or a database lock collection.
/// </summary>
public sealed class KeyedAppointmentBookingLock : IAppointmentBookingLock
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    public async Task<IAsyncDisposable> AcquireAsync(
        string professionalId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var key = $"{professionalId}|{date:yyyy-MM-dd}";
        var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));

        await semaphore.WaitAsync(cancellationToken);
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IAsyncDisposable
    {
        private int _released;

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                semaphore.Release();
            }

            return ValueTask.CompletedTask;
        }
    }
}
