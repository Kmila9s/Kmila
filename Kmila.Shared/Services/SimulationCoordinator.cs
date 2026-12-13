using Kmila.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services;

/// <summary>
/// Singleton (MAUI) / Scoped-per-circuit (Web) bridge from
/// <see cref="ProgramBuilder"/> engine events into
/// <see cref="SimulationParameters"/> + downstream side-effects
/// (snapshot capture, in-app toast, OS notification).
///
/// Lives for the entire app session / circuit so progress + completion
/// events keep flowing regardless of whether the Editor is mounted.
/// Before this service existed, the relay subscriptions lived on the
/// Editor component, so navigating away mid-run silently broke the
/// pipeline: the engine kept ticking inside the singleton Builder, but
/// the sidebar / projects-card "background sim" surfaces froze, the
/// run's snapshot was never captured, and the user was left without
/// any notification of the result.
///
/// Editor still subscribes to <see cref="ProgramBuilder.OnSimulationCompleted"/>
/// for its own waveform-merge + replay-doc work; Coordinator's
/// snapshot capture is independent (it uses
/// <see cref="WaveformData.FromSignalHistory"/> on the raw history).
/// </summary>
public class SimulationCoordinator : IDisposable
{
    // ── The engine's events, only for the runs this session started (EngineRunOwner; user decision 2026-12-13).
    // ProgramBuilder is one per process and its events carry no session: this coordinator is the session's one
    // listener, and the Editor and SimulationControl listen here, never to ProgramBuilder directly.

    /// <summary>This session's run produced its full history (after this coordinator stamped the run).</summary>
    public event Action<Interpreter.Services.SignalHistory>? RunCompleted;
    /// <summary>A live frame of this session's run.</summary>
    public event Action<Interpreter.Services.SignalHistory>? RunProgressUpdate;
    /// <summary>This session's run ended (true when it ran to the end); the run state is already stamped.</summary>
    public event Action<bool>? RunEnded;
    /// <summary>The engine aborted this session's run.</summary>
    public event Action<string>? RunError;
    /// <summary>A VHDL <c>report</c> of this session's run.</summary>
    public event Action<string>? RunReport;
    /// <summary>The run watchdog stopped this session's run.</summary>
    public event Action<RunStopReason>? RunWatchdogStopped;
    /// <summary>The engine of this session's run is ready.</summary>
    public event Action<Interpreter.Services.DeltaCycleEngine>? RunEngineReady;

    private readonly ProgramBuilder _builder;
    private readonly Ui.EngineRunOwner _runOwner;
    private readonly SimulationParameters _sim;
    private readonly SimulationSnapshotStore _snapshots;
    private readonly KmilaToastService _toast;
    private readonly ISimEndNotifier _pushNotifier;
    private readonly SelectedFPGA _fpga;
    private readonly Kmila.Shared.Repositories.Projects _projects;
    private readonly Traductor _traductor;
    private readonly ILogger<SimulationCoordinator> _log;
    private bool _disposed;

    /// <summary>
    /// Captured in <see cref="OnSimulationEnded"/> so the data-handler that
    /// fires immediately afterwards can still resolve the project — we can't
    /// read <c>Sim.RunningProjectId</c> there because <see cref="OnSimulationEnded"/>
    /// has already called <c>EndRun()</c> by that point.
    /// </summary>
    private int _lastEndedProjectId;

    /// <summary>Creates the simulation coordinator and wires up its dependencies.</summary>
    /// <param name="builder">Program builder that runs simulations and raises progress/end events.</param>
    /// <param name="sim">Shared simulation parameters/state.</param>
    /// <param name="snapshots">Store for captured simulation runs.</param>
    /// <param name="toast">Toast notification service.</param>
    /// <param name="pushNotifier">Notifier used to signal when a simulation ends.</param>
    /// <param name="fpga">Currently selected FPGA.</param>
    /// <param name="projects">Project repository.</param>
    /// <param name="traductor">Localization/translation service.</param>
    /// <param name="log">Logger.</param>
    /// <param name="runOwner">Which session started the engine's run: this coordinator acts only on its own session's runs.</param>
    public SimulationCoordinator(
        ProgramBuilder builder,
        SimulationParameters sim,
        SimulationSnapshotStore snapshots,
        KmilaToastService toast,
        ISimEndNotifier pushNotifier,
        SelectedFPGA fpga,
        Kmila.Shared.Repositories.Projects projects,
        Traductor traductor,
        ILogger<SimulationCoordinator> log,
        Ui.EngineRunOwner runOwner)
    {
        _builder = builder;
        _runOwner = runOwner;
        _sim = sim;
        _snapshots = snapshots;
        _toast = toast;
        _pushNotifier = pushNotifier;
        _fpga = fpga;
        _projects = projects;
        _traductor = traductor;
        _log = log;

        _builder.OnProgressAdvanced  += OnProgressAdvanced;
        _builder.OnSimulationEnded   += OnSimulationEnded;
        _builder.OnSimulationCompleted += OnSimulationCompleted;
        _builder.OnSimulationError   += OnSimulationError;
        _builder.OnSimulationProgressUpdate += OnProgressUpdate;
        _builder.OnReport            += OnReport;
        _builder.OnRunWatchdogStopped += OnWatchdogStopped;
        _builder.OnEngineReady       += OnEngineReady;
    }

    private bool Mine => _runOwner.IsOwnedBy(_sim);
    private void OnProgressUpdate(Interpreter.Services.SignalHistory history) { if (Mine) RunProgressUpdate?.Invoke(history); }
    private void OnReport(string message) { if (Mine) RunReport?.Invoke(message); }
    private void OnWatchdogStopped(RunStopReason reason) { if (Mine) RunWatchdogStopped?.Invoke(reason); }
    private void OnEngineReady(Interpreter.Services.DeltaCycleEngine engine) { if (Mine) RunEngineReady?.Invoke(engine); }

    /// <summary>
    /// The engine aborted the run. Toasted here (not in the Editor) so the
    /// student hears about it even when the Editor isn't mounted.
    /// </summary>
    private void OnSimulationError(string message)
    {
        if (!Mine) return;
        RunError?.Invoke(message);
        try
        {
            _toast.Notify(Kmila.Shared.Models.ToastMessages.Message(
                _traductor.T("SIM_LOG_ERROR"), message, BlazorBootstrap.ToastType.Danger));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[SimulationCoordinator] error toast failed");
        }
    }

    /// <summary>Engine progress tick → mirror into Sim so every subscriber re-renders.</summary>
    private void OnProgressAdvanced(double progress)
    {
        if (!Mine) return;
        _sim.SetProgress(progress);
    }

    /// <summary>
    /// Engine has finished (normally or via Stop). Stamp the terminal
    /// state on Sim so the sidebar / card drop their "running" surface
    /// even when the Editor isn't mounted to react. Fires BEFORE
    /// <see cref="OnSimulationCompleted"/>, so data-dependent work
    /// (snapshot, toast, push) lives there instead.
    /// </summary>
    private void OnSimulationEnded(bool ended)
    {
        if (!Mine) return;
        _lastEndedProjectId = _sim.RunningProjectId ?? 0;
        _sim.SetState(SimState.Complete);
        _sim.SetProgress(ended ? 100 : 0);
        _sim.EndRun();
        RunEnded?.Invoke(ended);
    }

    /// <summary>
    /// Engine produced a SignalHistory at the end of the run. Build the
    /// waveform, stamp the recovery cache, capture a snapshot to SQLite,
    /// and fire the in-app toast + OS push notification. Runs regardless
    /// of whether the Editor is mounted — that's the whole point.
    /// </summary>
    private async void OnSimulationCompleted(Interpreter.Services.SignalHistory history)
    {
        if (!Mine) return;
        RunCompleted?.Invoke(history);
        try
        {
            int projectId = _lastEndedProjectId;
            if (projectId <= 0) return;

            var wave = WaveformData.FromSignalHistory(history);
            // Long-run Phase 2: give the cached run its full on-disk history (no-op
            // for runs that fit in memory). The snapshot below still persists the
            // in-memory window only — Archive is never serialized.
            _builder.LastTrace?.AttachArchives(wave);
            _sim.StampCompleted(projectId, wave);

            // Persist the snapshot so the Runs tab + the 5-min recovery
            // window can both find the run later. Fire-and-forget — capture
            // failures log but never bubble up to the user.
            if (wave.Signals.Count > 0)
            {
                try
                {
                    await _snapshots.CaptureAsync(
                        projectId: projectId,
                        waveform : wave,
                        time     : _sim.Time,
                        scale    : _sim.Scale.ToString(),
                        fpgaModel: _fpga?.FPGA?.Model);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "[SimulationCoordinator] snapshot capture failed");
                }
            }

            // A run the engine aborted keeps its partial snapshot but is not
            // announced as complete (its error was toasted already).
            if (_builder.LastRunError != null) return;

            // Resolve project name for the toast / notification. If lookup
            // fails (project deleted mid-run, db locked), fall back to a
            // generic title — better to fire a slightly-less-informative
            // notification than to skip the user's feedback entirely.
            string projectName = "Kmila";
            try
            {
                var proj = await _projects.GetByAsync(projectId);
                if (!string.IsNullOrWhiteSpace(proj?.Name)) projectName = proj!.Name!;
            }
            catch (Exception ex)
            {
                // The run is titled "Kmila" instead of the project name.
                _log.LogWarning(ex, "[SimulationCoordinator] project {ProjectId} could not be read for the run title: {Reason}", projectId, ex.Message);
            }

            int signals = wave.Signals.Count;
            string bodyTemplate = _traductor.T("TOAST_SIM_COMPLETE_BODY_FMT");
            string body = string.Format(System.Globalization.CultureInfo.InvariantCulture, bodyTemplate, signals);

            // In-app toast — fires whether or not the user is on the editor.
            // KmilaToastService surfaces it in the top-center stack. Uses the
            // shared ToastMessages.Message builder so HelpText (timestamp)
            // matches every other toast site in the app.
            try
            {
                _toast.Notify(Kmila.Shared.Models.ToastMessages.Message(
                    projectName, body, BlazorBootstrap.ToastType.Success));
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "[SimulationCoordinator] toast notify failed");
            }

            // OS-level push notification. Web → browser Notification API.
            // MAUI → native iOS / Android. Implementations request permission
            // lazily on first call.
            try
            {
                await _pushNotifier.NotifySimEndAsync(projectName, body);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "[SimulationCoordinator] push notify failed");
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[SimulationCoordinator] OnSimulationCompleted failed");
        }
    }

    /// <summary>Unsubscribes from builder events and releases resources.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _builder.OnProgressAdvanced    -= OnProgressAdvanced;
        _builder.OnSimulationEnded     -= OnSimulationEnded;
        _builder.OnSimulationCompleted -= OnSimulationCompleted;
        _builder.OnSimulationError     -= OnSimulationError;
        _builder.OnSimulationProgressUpdate -= OnProgressUpdate;
        _builder.OnReport              -= OnReport;
        _builder.OnRunWatchdogStopped  -= OnWatchdogStopped;
        _builder.OnEngineReady         -= OnEngineReady;
        GC.SuppressFinalize(this);
    }
}
