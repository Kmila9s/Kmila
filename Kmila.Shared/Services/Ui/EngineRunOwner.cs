namespace Kmila.Shared.Services.Ui;

/// <summary>
/// Which session started the run of the shared engine. <see cref="ProgramBuilder"/> is one per process and its events
/// carry no session, so every Web circuit (every browser tab) hears every run. Each session's
/// <see cref="SimulationParameters"/> (scoped on Web and Wasm, the app's single one on MAUI) claims the engine when
/// <see cref="SimulationControl.StartAsync"/> starts a run, and the session's listeners act only on the runs it owns
/// (user decision 2026-12-13: the run layer is isolated per session). <see cref="SimulationCoordinator"/> is each
/// session's one listener: it filters the engine's events here and raises them again for the session.
/// The owner is held weakly, so a closed session (its waves, its handlers) is never kept alive by this singleton.
/// </summary>
public sealed class EngineRunOwner
{
    private WeakReference<SimulationParameters>? _owner;

    /// <summary><paramref name="session"/> starts the next run: the engine's events are its own until another session claims it.</summary>
    public void Claim(SimulationParameters session) => Volatile.Write(ref _owner, new WeakReference<SimulationParameters>(session));

    /// <summary>True when the run the engine reports was started by <paramref name="session"/>.</summary>
    public bool IsOwnedBy(SimulationParameters session) =>
        Volatile.Read(ref _owner) is { } owner && owner.TryGetTarget(out var s) && ReferenceEquals(s, session);
}
