using Kmila.Shared.Services.VisualRun;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// The one place the interface controls a running simulation (UI1). Before UI1 the same
/// pause, resume and stop logic was copied in the sidebar (NavMenu), the editor and the Visual
/// editor; now the editor's toolbar, the rail's running indicator, Home and the timeline all
/// call this service. A signal run is driven through <see cref="ProgramBuilder"/>'s timer and
/// <see cref="SimulationParameters"/>; a Visual run through its
/// <see cref="VisualRunCoordinator"/> (found in <see cref="VisualRunRegistry"/>). It consumes
/// those services without changing what they do. (Not to be confused with the engine's
/// <c>Interpreter.Services.SimulationRunner</c>, which runs the design.)
/// </summary>
public sealed class SimulationControl(
    SimulationParameters sim,
    ProgramBuilder builder,
    ReplayState replay,
    VisualRunRegistry visualRuns,
    BuildLog log,
    Traductor t)
{
    /// <summary>The project whose simulation is running or paused, if any.</summary>
    public int? RunningProjectId => sim.RunningProjectId;

    /// <summary>The running simulation is a Visual run (widgets), not a signal run.</summary>
    public bool IsVisualRun => sim.RunningProjectId.HasValue && sim.RunningMode == SimMode.Visual;

    /// <summary>A simulation is running or paused.</summary>
    public bool IsActive => sim.RunningProjectId.HasValue
        && (IsVisualRun || sim.State is SimState.Running or SimState.Paused);

    /// <summary>The active simulation is paused.</summary>
    public bool IsPaused => IsVisualRun ? VisualCoordinator()?.IsPaused == true : sim.State == SimState.Paused;

    /// <summary>Progress of a signal run, 0–100 (a Visual run has no end).</summary>
    public double Progress => sim.Progress;

    /// <summary>Pauses the active simulation; the live step replay pauses with it.</summary>
    public void Pause()
    {
        if (IsVisualRun)
        {
            if (VisualCoordinator() is { IsPaused: false } coord) coord.Pause();
            return;
        }
        if (sim.State != SimState.Running) return;
        builder.PauseTimer();
        // State first, so the replay's change handler sees Paused and does not repeat the work.
        sim.SetState(SimState.Paused);
        if (replay.IsLiveActive && !replay.IsLivePaused) replay.LivePause();
        log.Info(t.T("SIM_LOG_PAUSED"));
    }

    /// <summary>Resumes a paused simulation. A breakpoint pause resumes with its breakpoints muted (run to the end).</summary>
    public void Resume()
    {
        if (IsVisualRun)
        {
            if (VisualCoordinator() is { IsPaused: true } coord) coord.Resume();
            return;
        }
        if (sim.State != SimState.Paused) return;
        if (replay.IsLivePaused) replay.LiveResume();
        builder.ContinueTimer();
        sim.SetState(SimState.Running);
        log.Info(t.T("SIM_LOG_RESUMED"));
    }

    /// <summary>
    /// Stops the active simulation. The run ends through <see cref="SimulationCoordinator"/>
    /// (it records which project the waveform belongs to before ending the run), so this never
    /// calls <see cref="SimulationParameters.EndRun"/> itself.
    /// </summary>
    public void Stop()
    {
        if (IsVisualRun)
        {
            VisualCoordinator()?.Stop();
            return;
        }
        if (sim.State is not (SimState.Running or SimState.Paused)) return;
        builder.StopTimer();
        sim.SetState(SimState.Complete);
        sim.SetProgress(0);
        log.Warn(t.T("SIM_LOG_STOPPED"));
    }

    private VisualRunCoordinator? VisualCoordinator() =>
        sim.RunningProjectId is int pid && visualRuns.TryGet(pid, out var coord) ? coord : null;
}
