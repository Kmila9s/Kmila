namespace Kmila.Frontend;

/// <summary>
/// The lock that still serialises design loads (v3.2.7 C1: each load has its own registries, its
/// <see cref="Interpreter.Services.DesignContext"/>, so nothing is reset any more; the lock goes in C7,
/// once the rest of the shared state — the evaluation scope, the run's singletons — is per run too).
/// </summary>
public static class EngineState
{
    private static readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Serialises design loads until C7 removes the remaining shared state.
    /// </summary>
    public static IDisposable Enter(CancellationToken cancellationToken = default)
    {
        _gate.Wait(cancellationToken);
        return new Releaser();
    }

    private sealed class Releaser : IDisposable
    {
        private int _released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0) _gate.Release();
        }
    }
}
