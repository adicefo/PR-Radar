using System.Collections.Concurrent;

namespace PrRadar.Api.Sync;

/// <summary>
/// One sync at a time per repository, so a manual sync and the background sync never write the same pull requests
/// at once. In-process only, which matches running a single API instance.
/// </summary>
public sealed class RepositorySyncLocks
{
    private readonly ConcurrentDictionary<int, SemaphoreSlim> locks = new();

    /// <summary>Waits for the repository's lock. Dispose the result to release it.</summary>
    public async Task<IDisposable> AcquireAsync(int trackedRepositoryId, CancellationToken cancellationToken)
    {
        var semaphore = locks.GetOrAdd(trackedRepositoryId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}
