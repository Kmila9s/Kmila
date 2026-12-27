using BlazorBootstrap;
using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services.VisualRun;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// The one place the interface builds, starts and controls a simulation (UI1). Before UI1 the
/// same logic lived inside the editor page, and pause, resume and stop were copied in the sidebar
/// (NavMenu) and the Visual editor; now the editor's toolbar, the rail's running indicator, Home,
/// the Visual editor and the timeline all call this service. A signal run is driven through
/// <see cref="ProgramBuilder"/> and <see cref="SimulationParameters"/>; a Visual run through its
/// <see cref="VisualRunCoordinator"/> (found in <see cref="VisualRunRegistry"/>). It consumes
/// those services without changing what they do. (Not to be confused with the engine's
/// <c>Interpreter.Engine.SimulationRunner</c>, which runs the design.)
/// </summary>
public sealed class SimulationControl(
    SimulationParameters sim,
    ProgramBuilder builder,
    ReplayState replay,
    VisualRunRegistry visualRuns,
    BuildLog log,
    Traductor t,
    SelectedFPGA fpga,
    ApplicationDbContext db,
    ProjectFiles projectFiles,
    ProblemsList problems,
    KmilaToastService toasts,
    ILogger<SimulationControl> logger,
    EngineRunOwner runOwner,
    SimulationCoordinator runs)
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

    /// <summary>No target FPGA is chosen: build and run are blocked until one is.</summary>
    public bool NoFpga => fpga.FPGA == null || string.IsNullOrEmpty(fpga.FPGA.Model);

    /// <summary>The stimuli come from a VHDL testbench rather than the port timeline.</summary>
    public bool UsesTestbench => sim.StimulusMode == StimulusSource.Testbench;

    /// <summary>The file compiled by the last successful build.</summary>
    private ProjectFile? LastBuiltFile { get; set; }

    /// <summary>A source changed after the last successful build (<see cref="SourcesChanged"/>).</summary>
    private bool _sourcesChanged;

    /// <summary>
    /// Compiles <paramref name="target"/> and refreshes <see cref="ProblemsList"/>. Refuses
    /// without a target FPGA (resource validation and the target's primitives need one) and
    /// says so in the log and a toast. A failure that throws is added to the diagnostics with
    /// its position, so the problems list and the editor's markers show it.
    /// With <paramref name="check"/> (⌘B, «Revisar sintaxis») a design that loads but has what a check rejects
    /// (<see cref="Kmila.Frontend.DesignResult.CheckErrors"/>: errors and the forms GHDL rejects) is a failed build,
    /// as <c>kmila check</c> (rule 26, user decision 2026-12-11, M6/P11); a build before a run stays permissive.
    /// </summary>
    public async Task<bool> BuildAsync(ProjectFile target, bool check = false)
    {
        if (NoFpga)
        {
            log.Warn(t.T("RUNBAR_FPGA_REQUIRED"));
            toasts.Notify(ToastMessages.Message(t.T("COMMON_ERROR"), t.T("RUNBAR_FPGA_REQUIRED"), ToastType.Warning));
            return false;
        }

        sim.SetState(SimState.Building);
        log.Info($"{t.T("SIM_LOG_BUILDING")}: {target.FileName}");
        // A build can fail before it loads a design (an unknown library): the builder then still
        // holds the previous design, which must not take this build's failure (UI2-B2).
        var previous = builder.Design;
        try
        {
            // NoFpga was checked above: the estimates use the target's fabric (rule 28).
            var ok = await builder.BuildAsync(target, fabric: fpga.FPGA!.FabricProfile());
            problems.Refresh();
            if (ok && check && builder.Design?.CheckErrors is { Count: > 0 } rejected)
            {
                // Each rejection on its own line, as kmila check writes it (file:line:col: error [code]: reason).
                sim.SetState(SimState.BuildError);
                log.Error($"{t.T("SIM_LOG_BUILD_FAILED")}: {rejected[0].Format(target.FileName)}");
                foreach (var d in rejected.Skip(1)) log.Error(d.Format(target.FileName));
                return false;
            }
            if (ok)
            {
                // Build checks the active tab while Run may target the entry point, so "built"
                // alone no longer says which design is compiled; NeedsBuild compares against this.
                LastBuiltFile = target;
                _sourcesChanged = false;
                sim.SetState(SimState.BuiltOk);
                log.Success(t.T("SIM_LOG_BUILD_OK"));
            }
            else
            {
                sim.SetState(SimState.BuildError);
                log.Error(t.T("SIM_LOG_BUILD_FAILED"));
            }
            return ok;
        }
        catch (Exception ex)
        {
            // FromAnyException places a parser error on the offending name and keeps the
            // position of any other positioned failure, so the student sees where it is.
            // The builder keeps the previous design when the load fails before it (an unknown
            // library); that design's problems are not this build's. Until the engine reports such a
            // failure as a diagnostic of the load (reverse queue M1), it is told apart by reference.
            var fresh = ReferenceEquals(builder.Design, previous) ? null : builder.Design;
            try
            {
                var failure = Parser.Models.Diagnostic.FromAnyException(ex, fresh?.SourceText, "BUILD-FAILED");
                if (fresh is not null)
                {
                    fresh.Diagnostics.Add(failure);
                    problems.Refresh();
                }
                else problems.ShowFailure(failure, target.RelativePath);
            }
            catch (Exception diagEx)
            {
                // The build failure itself goes to the log below; only its diagnostic entry is lost.
                logger.LogWarning(diagEx, "[SimulationControl] the build failure could not be added to the diagnostics: {Reason}", diagEx.Message);
                problems.Refresh();
            }
            sim.SetState(SimState.BuildError);
            log.Error($"{t.T("SIM_LOG_BUILD_FAILED")}: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Whether <paramref name="target"/> must be compiled before running: nothing is built yet,
    /// the last build failed (the code may be fixed now), a source changed since, or the built design
    /// is another file.
    /// </summary>
    public bool NeedsBuild(ProjectFile? target)
    {
        if (_sourcesChanged || sim.State is not (SimState.BuiltOk or SimState.Complete)) return true;
        return target != null && !ReferenceEquals(target, LastBuiltFile)
            && (LastBuiltFile == null
                || !string.Equals(target.RelativePath, LastBuiltFile.RelativePath, StringComparison.Ordinal));
    }

    /// <summary>
    /// A design source changed (an edit in Code, or Blocks written into the code): the compiled
    /// design no longer matches it, so the next Run builds again instead of simulating the old one.
    /// </summary>
    public void SourcesChanged() => _sourcesChanged = true;

    /// <summary>
    /// Checks and records the stimulus choice, then, on the WASM head (whose disk can lag the database), writes the
    /// design files missing on disk from the database (<see cref="ProjectFiles.MaterializeToDiskAsync"/>): the
    /// testbench and elaboration paths read the sources from disk. False (with a toast) when the testbench mode has no file.
    /// </summary>
    public async Task<bool> PrepareRunAsync(Project? project, int projectId)
    {
        if (UsesTestbench && string.IsNullOrWhiteSpace(sim.TestbenchFile))
        {
            toasts.Notify(ToastMessages.Message(t.T("COMMON_ERROR"), t.T("WORKBENCH_NO_SELECTION"), ToastType.Danger));
            return false;
        }

        // The per-project testbench choice is restored the next time the project opens.
        // Settings reads and writes log their own failure and never throw (ApplicationDbContext).
        if (UsesTestbench) await db.SetProjectTestbenchAsync(projectId, sim.TestbenchFile!);
        else await db.ClearProjectTestbenchAsync(projectId);

        // Where the disk is Kmila's mirror (WASM) its missing files are written back (each failure is logged; the
        // per-run safety net retries); elsewhere a file missing on disk was deleted outside Kmila (UI2-F).
        if (project != null) await projectFiles.RefreshMirrorAsync(project);
        return true;
    }

    /// <summary>
    /// Starts a signal run of the built design for <paramref name="projectId"/> on a worker
    /// thread, so it goes on if the user leaves the editor (returning re-attaches through the
    /// builder's events). Uses the port timeline, or the testbench in testbench mode.
    /// </summary>
    public async Task StartAsync(int projectId, string? projectBasePath)
    {
        var ports = sim.GetPortMomentsForRun();
        var durationNs = sim.GetDurationNs();

        sim.SetState(SimState.Running);
        sim.SetProgress(0);
        sim.BeginRun(projectId);
        // The engine is shared by every session: from here on its events are this session's (EngineRunOwner).
        runOwner.Claim(sim);
        log.Info($"{t.T("SIM_LOG_STARTING")} · {sim.Time} {sim.Scale}");

        // The project's clock override wins, otherwise the board's default (or a safe 50 MHz).
        var fpgaDefault = fpga.FPGA?.Clocking?.GetDefaultSimClockMhz() ?? 50;
        var clockMhz = sim.GetEffectiveClockMhz(fpgaDefault);

        var initialValues = StimulusOptions.ParsePolicyOrLrm(await db.GetSettingAsync(AppSettings.KEY_INITIAL_VALUES));
        if (initialValues == Interpreter.Engine.Models.InitialValuePolicy.Didactic)
            log.Info(t.T("SIM_LOG_DIDACTIC_INITIAL_VALUES"));

        // Say which clock the run drives (the clock-named port); a testbench drives its own.
        var useTestbench = UsesTestbench && !string.IsNullOrWhiteSpace(sim.TestbenchFile);
        var testbenchFile = sim.TestbenchFile;
        if (useTestbench)
            log.Info(t.T("SIM_LOG_WORKBENCH_RUNNING_FMT", testbenchFile));
        else if (builder.Design?.Ir is { } top && ClockPortPolicy.Suggest(top) is { } clk)
            log.Info(t.T("SIM_LOG_AUTOCLOCK_DRIVING_FMT", clk.Name, clockMhz));

        // Single-threaded WASM: the loop runs on the browser's only thread, so give it one frame
        // to paint the "busy" notice (its CSS spinner keeps turning on the compositor).
        if (OperatingSystem.IsBrowser()) await Task.Delay(50);

        var fast = sim.FastMode;
        // A pause pressed while the run is still starting (no engine yet) only changes the state; the
        // runner it would pause does not exist. Carry it into the run once its engine is ready (UI2-C4).
        void CarryEarlyPause(Interpreter.Engine.DeltaCycleEngine _)
        {
            runs.RunEngineReady -= CarryEarlyPause;
            if (sim.State == SimState.Paused) builder.PauseTimer();
        }
        runs.RunEngineReady += CarryEarlyPause;
        _ = Task.Run(async () =>
        {
            try
            {
                if (useTestbench)
                    await builder.RunTestbenchAsync(projectBasePath ?? string.Empty, testbenchFile!, durationNs,
                        systemClockMhz: clockMhz, fastRun: fast);
                else
                    await builder.RunSimulationAsync(ports, durationNs,
                        systemClockMhz: clockMhz, fastRun: fast, initialValues: initialValues);
            }
            catch (Kmila.Frontend.DesignLoadException ex)
            {
                // The testbench did not load (analysis, elaboration, no entity): nothing ran, so it is a failed
                // compilation with its problems, not a simulation error (P7). The last diagnostic is the failure.
                runs.RunEngineReady -= CarryEarlyPause;
                // The student's design, not the App, failed: information for the log (the user reads it in Output).
                logger.LogInformation(ex, "[SimulationControl] the testbench {File} of project {Project} did not load", ex.File, projectId);
                problems.Show(ex.Diagnostics, ex.File);
                var failure = ex.Diagnostics[^1].Format(ex.File);
                sim.SetState(SimState.BuildError);
                sim.EndRun();
                log.Error($"{t.T("SIM_LOG_BUILD_FAILED")}: {failure}");
                toasts.Notify(ToastMessages.Message(t.T("SIM_LOG_BUILD_FAILED"), failure, ToastType.Danger));
            }
            catch (Exception ex)
            {
                // The whole exception (stack and inner) goes to the application log; the user
                // reads where and why, as `kmila check` writes an analysis error.
                runs.RunEngineReady -= CarryEarlyPause;
                logger.LogError(ex, "[SimulationControl] the simulation of project {Project} failed", projectId);
                var detail = Parser.Models.Diagnostic.Describe(ex, builder.Design?.SourcePath ?? "design");
                sim.SetState(SimState.BuildError);
                sim.EndRun();
                log.Error($"{t.T("SIM_LOG_ERROR")}: {detail}");
                toasts.Notify(ToastMessages.Message(t.T("SIM_LOG_ERROR"), detail, ToastType.Danger));
            }
        });
    }

    /// <summary>Pauses the active simulation; the live step replay pauses with it.</summary>
    public void Pause()
    {
        if (IsVisualRun)
        {
            if (sim.RunningProjectId is int pid) visualRuns.Pause(pid);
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
            if (sim.RunningProjectId is int pid) visualRuns.Resume(pid);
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
