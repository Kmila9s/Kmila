using Debugger;
using Kmila.Frontend;
using Kmila.Shared.Models;
using Kmila.Shared.Services.Board;
using LibraryCompiler.Repositories;
using Parser.Models;
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Models;
namespace Kmila.Shared.Services;

/// <summary>
/// Manages the building and simulation of a VHDL program.
/// </summary>
public class ProgramBuilder : IDisposable
{
    /// <summary>
    /// Occurs when the simulation has ended.
    /// </summary>
    public event Action<bool>? OnSimulationEnded;

    /// <summary>
    /// Phase B (2026-05-19): forwarded from
    /// <see cref="Interpreter.Engine.SimulationRunner.OnEngineReady"/> so
    /// scoped consumers (Editor's Replay tab) can attach to the live engine
    /// without taking a hard reference to the runner. Fires once per run,
    /// right after the engine is initialised and before the first tick.
    /// </summary>
    public event Action<Interpreter.Engine.DeltaCycleEngine>? OnEngineReady;
    /// <summary>
    /// Occurs when the simulation progress has advanced.
    /// </summary>
    public event Action<double>? OnProgressAdvanced;
    /// <summary>
    /// Occurs when build progress is updated (progress 0-1, message).
    /// </summary>
    public event Action<float, string>? OnBuildProgressChanged;
    /// <summary>
    /// Occurs when a build error occurs.
    /// </summary>
    public event Action<string, string?>? OnBuildError;

    /// <summary>
    /// The engine aborted a running simulation (message from the runner).
    /// Raised on the simulator thread, before <see cref="OnSimulationEnded"/>(false).
    /// </summary>
    public event Action<string>? OnSimulationError;

    /// <summary>
    /// Occurs when build completes successfully.
    /// </summary>
    public event Action<string>? OnBuildCompleted;
    /// <summary>
    /// Occurs when build is cancelled by user.
    /// </summary>
    public event Action<string>? OnBuildCancelled;
    /// <summary>
    /// Occurs when the simulation completes with waveform data.
    /// </summary>
    public event Action<SignalHistory>? OnSimulationCompleted;
    /// <summary>
    /// Fires periodically during a running simulation with the live
    /// <see cref="SignalHistory"/> so the UI can grow the waveform in
    /// real time. Throttled by <see cref="ProgressUpdateIntervalMs"/>;
    /// stops firing once the run ends — the final state arrives via
    /// <see cref="OnSimulationCompleted"/>.
    /// </summary>
    public event Action<SignalHistory>? OnSimulationProgressUpdate;
    /// <summary>
    /// Fires for each VHDL <c>report</c> statement executed during a run.
    /// Workbench (testbench) mode surfaces these in the Output panel so the
    /// user can read a testbench's self-check messages; the port-moment path
    /// simply has no subscriber. Forwarded from
    /// <see cref="Interpreter.Engine.SimulationRunner.OnReport"/>.
    /// </summary>
    public event Action<string>? OnReport;
    /// <summary>
    /// Tick rate (ms) for live waveform refreshes. 200 ms ≈ 5 Hz, which
    /// feels real-time without burning UI cycles on long sims; the merge
    /// is incremental so per-tick cost scales with new transitions, not
    /// total sim length.
    /// </summary>
    private const int ProgressUpdateIntervalMs = 200;
    /// <summary>
    /// The design produced by the most recent build: entities, diagnostics
    /// (mutable, so the editor can append build errors) and the parsed text.
    /// Null until the first build.
    /// </summary>
    public DesignResult? Design { get; private set; }

    /// <summary>
    /// The project <see cref="Design"/> belongs to (null before the first build). The builder is
    /// shared by the whole app, so a page showing a project checks this before showing the design:
    /// opening project B must not list the entities last built for project A.
    /// </summary>
    public int? DesignProjectId { get; private set; }

    /// <summary>The project's units and their instances, from the last build (null before one).</summary>
    public DesignHierarchy? Hierarchy { get; private set; }

    /// <summary>The fabric <see cref="Hierarchy"/> estimates on (the target FPGA's at build time).</summary>
    public Interpreter.Synthesis.FabricProfile? HierarchyFabric { get; private set; }
    private DesignHierarchy? _otherFabricHierarchy;
    private Interpreter.Synthesis.FabricProfile? _otherFabric;

    /// <summary>
    /// The last build's hierarchy estimated on <paramref name="fabric"/>: the build's own when it used
    /// that fabric; otherwise (the target FPGA changed after the build) the build's units priced on
    /// it (<see cref="DesignHierarchy.WithFabric"/>, nothing parsed again), kept until the next build
    /// or another fabric. Null before a build.
    /// </summary>
    public DesignHierarchy? HierarchyFor(Interpreter.Synthesis.FabricProfile fabric)
    {
        if (Hierarchy is null || Equals(HierarchyFabric, fabric)) return Hierarchy;
        if (_otherFabricHierarchy is null || !Equals(_otherFabric, fabric))
        {
            _otherFabricHierarchy = Hierarchy.WithFabric(fabric);
            _otherFabric = fabric;
        }
        return _otherFabricHierarchy;
    }

    // This builder's compilations report here (each load uses it through DesignRequest.Progress, v3.2.7 C2).
    private readonly ProgressReporter _progress = new();

    /// <summary>
    /// The libraries compiled for the most recent build/run (packages and the
    /// functions/types they publish). Surfaced so the Editor's entity-scope
    /// viewer can list what the imported libraries expose. Empty until a build
    /// that resolves at least one `use` clause runs.
    /// </summary>
    public IReadOnlyList<CompiledLibrary> CompiledLibraries => _libraries?.Compiled ?? System.Array.Empty<CompiledLibrary>();

    /// <summary>
    /// The libraries compiled for the most recent build, each with the symbols it publishes (neutral view, v3.3.1 A3):
    /// empty until a build that resolves at least one library clause runs.
    /// </summary>
    public IReadOnlyList<HdlLibraryView> Libraries => _libraries?.Catalog ?? [];

    private PreparedLibraries? _libraries;
    /// <summary>The libraries <paramref name="sources"/> import (null without library services or when none is needed).</summary>
    private Task<PreparedLibraries?> PrepareLibrariesAsync(IReadOnlyList<string> sources, CancellationToken ct) =>
        _hdlLibraries?.PrepareAsync(sources, ct) ?? Task.FromResult<PreparedLibraries?>(null);

    /// <summary>
    /// Gets whether a build is currently in progress.
    /// </summary>
    public bool IsBuilding { get; private set; }
    /// <summary>
    /// Gets the signal history from the last simulation run.
    /// </summary>
    public SignalHistory? SimulationHistory => _simulationRunner?.Engine?.History;
    /// <summary>Error that aborted the last simulation run, or null when it completed or was stopped.</summary>
    public string? LastRunError => _simulationRunner?.Error;
    // Active run driver (event-driven in both run modes; Fast mode only drops the live visuals).
    private SimulationRunner? _simulationRunner;
    // Cancellation token source for cooperative cancellation of async operations
    private readonly CancellationTokenSource _cts = new();

    // Library services (optional): compile the libraries the project's sources import before each load.
    private readonly HdlLibraries? _hdlLibraries;

    // Long-run Phase 2: per-run on-disk trace (null on hosts without a trace store,
    // e.g. WASM — those keep the Phase-1 rolling windows).
    private readonly Services.Trace.TraceStorage? _traceStorage;

    /// <summary>
    /// Trace of the most recent run (long-run Phase 2). After the run, when the
    /// in-memory history cap evicted samples, <see cref="Services.Trace.TraceSession.IsComplete"/>
    /// is true and <see cref="Services.Trace.TraceSession.AttachArchives"/> gives the
    /// post-run waveform its full on-disk history. Disposed (file deleted) when the
    /// next run starts.
    /// </summary>
    public Services.Trace.TraceSession? LastTrace { get; private set; }

    // Long-run safety net (null = no watchdog, e.g. test harnesses using new()).
    private readonly RunWatchdog? _watchdog;

    // The board, where the host registers one: every load carries its blocks library, or how to get it (BoardUnitHints.WithBoard).
    private readonly IBoardHost? _board;

    /// <summary>
    /// Why the most recent run was stopped by the <see cref="RunWatchdog"/>;
    /// <see cref="RunStopReason.None"/> when it ended normally or by the user.
    /// </summary>
    public RunStopReason LastRunStopReason { get; private set; }

    /// <summary>
    /// Raised (on a timer thread) when the <see cref="RunWatchdog"/> stops a run to
    /// protect disk or memory, just before the run is stopped. The usual
    /// <see cref="OnSimulationEnded"/>(false) / <see cref="OnSimulationCompleted"/>
    /// follow, so the partial waveform still renders.
    /// </summary>
    public event Action<RunStopReason>? OnRunWatchdogStopped;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProgramBuilder"/> class.
    /// </summary>
    /// <param name="libraries">
    /// DI-supplied library services, one per language that has libraries (v3.3.1 A3). Optional — when null
    /// no library is compiled and the load relies on the engine's built-in packages; test harnesses that
    /// construct <see cref="ProgramBuilder"/> via <c>new()</c> get that path.
    /// </param>
    /// <param name="traceStorage">
    /// Long-run Phase 2 trace store (optional). When present, history the in-memory
    /// cap evicts is spilled to a per-run file instead of being dropped.
    /// </param>
    /// <param name="watchdog">
    /// Long-run safety net (optional). When present, every run is watched and stopped
    /// gracefully before it exhausts trace storage or memory.
    /// </param>
    /// <param name="board">
    /// The board (optional; desktop hosts with KmilaHardware register it). When present its blocks library goes with every
    /// load as implicit sources (P26), so a design with <c>use work.kmila_hw.all</c> runs without copying the files.
    /// </param>
    public ProgramBuilder(HdlLibraries? libraries = null,
                          Services.Trace.TraceStorage? traceStorage = null,
                          RunWatchdog? watchdog = null,
                          IBoardHost? board = null)
    {
        _hdlLibraries = libraries;
        _traceStorage = traceStorage;
        _watchdog = watchdog;
        _board = board;

        // Subscribe to this builder's ProgressReporter: its loads report through it (DesignRequest.Progress, v3.2.7 C2)
        _progress.ProgressChanged += OnInterpreterProgressChanged;
        _progress.ErrorOccurred += OnInterpreterError;
        _progress.Completed += OnInterpreterCompleted;
        _progress.CancellationRequested += OnInterpreterCancellationRequested;
    }

    /// <summary>
    /// Handles progress updates from the Interpreter's ProgressReporter.
    /// </summary>
    private void OnInterpreterProgressChanged(object? sender, ProgressEventArgs e)
    {
        var (progress, message) = e.Update.ToTuple();
        OnBuildProgressChanged?.Invoke(progress, message);
    }

    /// <summary>
    /// Handles error events from the Interpreter's ProgressReporter.
    /// </summary>
    private void OnInterpreterError(object? sender, ProgressEventArgs e)
    {
        OnBuildError?.Invoke(e.Update.Message, e.Update.Detail);
    }

    /// <summary>
    /// Handles completion events from the Interpreter's ProgressReporter.
    /// </summary>
    private void OnInterpreterCompleted(object? sender, ProgressEventArgs e)
    {
        IsBuilding = false;
        OnBuildCompleted?.Invoke(e.Update.Message);
    }

    /// <summary>
    /// Handles cancellation request events from the Interpreter's ProgressReporter.
    /// </summary>
    private void OnInterpreterCancellationRequested(object? sender, ProgressEventArgs e)
    {
        IsBuilding = false;
        OnBuildCancelled?.Invoke(e.Update.Message);
    }

    /// <summary>The HDL files of the project at <paramref name="basePath"/>, <paramref name="target"/> among them; only that file when there is no folder.</summary>
    private static IReadOnlyList<string> SourcesOf(IHdlFrontend frontend, string? basePath, string target)
    {
        if (string.IsNullOrEmpty(basePath) || !Directory.Exists(basePath)) return [target];
        var sources = frontend.DiscoverSources(basePath);
        return sources.Contains(target) ? sources : [.. sources, target];
    }

    /// <summary>What every load of a project asks for: its sources, the file to parse, the libraries they import and the board's.</summary>
    private DesignRequest RequestFor(IReadOnlyList<string> sources, string target, PreparedLibraries? libraries) => new DesignRequest
    {
        Files = sources,
        ParseTarget = target,
        Libraries = libraries, // seeded into the load's own registries (v3.2.7 C1)
    }.WithBoard(_board);

    /// <summary>
    /// Loads <paramref name="target"/> with its project as a build does (sources, compiled libraries, the board's library)
    /// and changes nothing here: <see cref="Design"/>, <see cref="Hierarchy"/> and the build's progress stay as they are.
    /// The Visual view reads its design with it.
    /// </summary>
    /// <exception cref="Parser.Models.ParserException">A referenced library is unknown: the error is at the clause that names it.</exception>
    public async Task<DesignResult> LoadAsync(string? basePath, string target, CancellationToken ct = default)
    {
        var frontend = Frontends.ForPath(target);
        var sources = SourcesOf(frontend, basePath, target);
        var libraries = await PrepareLibrariesAsync(sources, ct).ConfigureAwait(false);
        return frontend.LoadDesign(RequestFor(sources, target, libraries), ct);
    }

    /// <summary>
    /// Builds the program from the specified project file.
    /// </summary>
    /// <param name="file">The project file to build.</param>
    /// <param name="ct">Token to cooperatively cancel the build.</param>
    /// <param name="fabric">The target FPGA's fabric, for the resource estimates (the generic one when null).</param>
    /// <returns>True if the build was successful, otherwise false.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the build is cancelled by the user.</exception>
    /// <remarks>
    /// Async because the library-compile step awaits real I/O
    /// (FileSystemBlobStore reads/writes). Calling it via
    /// <c>.GetAwaiter().GetResult()</c> from the Blazor UI thread deadlocks
    /// when the inner awaits' continuations try to resume on the captured
    /// sync context — that produced a silent first-run freeze that only
    /// cleared on Blazor Server after F5 (singleton cache hit) and never
    /// cleared on MAUI BlazorWebView.
    /// </remarks>
    public async Task<bool> BuildAsync(ProjectFile file, CancellationToken ct = default, Interpreter.Synthesis.FabricProfile? fabric = null)
    {
        IsBuilding = true;

        // Start a cancellable operation in the ProgressReporter
        _progress.Reset();
        _progress.StartCancellableOperation();

        try
        {
            // Honor sub-directory layout: files can live in BasePath/<DirectoryPath>/<FileName>
            // since the file-tree refactor. Empty DirectoryPath collapses to BasePath/<FileName>.
            string filePath = Repositories.ProjectFiles.GetDiskPath(file.Project.BasePath, file);
            var language = HdlLanguages.FromPath(filePath)
                ?? throw new InvalidOperationException($"File not valid: {Path.GetFileName(filePath)}");
            var frontend = Frontends.For(language);

            // Check for cancellation before starting parse
            _progress.ThrowIfCancellationRequested();

            var sources = SourcesOf(frontend, file.Project?.BasePath, filePath);

            // Resolve the libraries the whole project imports before parsing,
            // failing loudly on an unknown/undeclared library (continuing would
            // only produce confusing "unknown function" diagnostics).
            var compiled = await PrepareLibrariesAsync(sources, ct).ConfigureAwait(false);
            if (compiled != null) _libraries = compiled;

            // Clean engine state, scan every project source (cross-file
            // entities, package subtypes, declared names), then parse the file
            // being built.
            Hierarchy = null;
            _otherFabricHierarchy = null;
            DesignProjectId = file.Project?.Id ?? file.ProjectId;
            Design = frontend.LoadDesign(RequestFor(sources, filePath, compiled) with { Progress = _progress }, ct);
            Design.ThrowIfFailed();

            // Check for cancellation after parse
            _progress.ThrowIfCancellationRequested();

            if (Design.Units.Count == 0)
                throw new InvalidOperationException("File not valid");

            // The units of the whole project and how its instances resolve (generic maps applied):
            // the schematic, the entity cards and the utilization gauge share its netlists. What
            // it cannot read is a warning of the build, with the reason.
            Hierarchy = DesignHierarchy.Of(Design, fabric, ct); // the units this load parsed: the project is scanned once (v3.3.0 C, S6)
            HierarchyFabric = fabric ?? Interpreter.Synthesis.FabricProfile.Default;
            Design.Diagnostics.AddRange(Hierarchy.Diagnostics);

            return true;
        }
        catch (OperationCanceledException)
        {
            IsBuilding = false;
            throw;
        }
        catch
        {
            IsBuilding = false;
            throw;
        }
    }
    /// <summary>
    /// Runs a full simulation using SimulationRunner.
    /// </summary>
    /// <param name="portMoments">Port moment configurations from the UI.</param>
    /// <param name="totalNs">Total simulated time in nanoseconds (exact: a <see cref="TimeSpan"/> only holds 100 ns steps).</param>
    /// <param name="systemClockMhz">
    /// Effective system clock frequency (MHz) for this run. Resolved by the
    /// caller from the selected FPGA's default and any per-project override.
    /// Defaults to 50 MHz when the caller didn't compute one (kept for
    /// call sites that predate the FPGA-sourced clock).
    /// </param>
    /// <param name="fastRun">When true, runs without per-tick throttling for maximum speed.</param>
    /// <param name="initialValues">Initial values of objects declared without <c>:=</c> (the app setting).</param>
    /// <param name="cancellation">The caller's limit (e.g. a page's time limit): it stops the run even when it fires before the runner starts.</param>
    public async Task RunSimulationAsync(
        List<PortMomentConfiguration>? portMoments,
        long totalNs,
        int systemClockMhz = 50,
        bool fastRun = false,
        InitialValuePolicy initialValues = InitialValuePolicy.Lrm,
        CancellationToken cancellation = default)
    {
        // The top design unit (the first with a body unless an entry was named), with its instances inlined: a top that
        // instantiates units of other files runs with them, as the testbench run and the CLI do (UI queue M9).
        var top = Design?.TopUnit
            ?? throw new InvalidOperationException("No entity with architecture found.");
        var frontend = Frontends.For(Design.Ir!);
        var unit = Flattened(frontend, Design, top.Name, "design", Design.Sources.Count, failure => failure);
        var design = frontend.PickTop(unit.Units, top.Name)?.Design
            ?? throw new InvalidOperationException($"the elaborated design has no entity \"{top.Name}\" with an architecture");

        // Build simulation config from UI parameters
        // The clock is the clock-named port, proposed visibly (the «auto clock» badge).
        var config = StimulusBuilder.BuildConfig(design, portMoments, totalNs,
            systemClockMhz: systemClockMhz,
            options: new StimulusOptions { InitialValues = initialValues },
            sourceName: Design.SourcePath);

        // Surface the config to stdout (and therefore /logs via the Console
        // redirector wired up in Program.cs) so the user can see exactly what
        // the auto-clock + stimulus injector produced. Wrapped in try/catch
        // because null values on a Variable's getters would otherwise crash
        // the entire Run click before the simulator gets a chance.
        try
        {
            Console.WriteLine($"[Sim] Entity={design.Name} ports={design.Ports.Count} " +
                $"durationFs={config?.DurationFs} clocks={config?.Clocks?.Count ?? 0} stimuli={config?.Stimuli?.Count ?? 0}");
            if (config?.Clocks != null)
            {
                foreach (var clk in config.Clocks)
                {
                    if (clk == null) continue;
                    Console.WriteLine($"[Sim.Clock] name={clk.Signal?.Name ?? "?"} " +
                        $"halfPeriodFs={clk.HalfPeriodFs} initialHigh={clk.InitialHigh}");
                }
            }
            foreach (var p in design.Ports)
                Console.WriteLine($"[Sim.Port] name={p.Name} dir={p.PortMode} size={p.Width}");
        }
        catch (Exception diagEx)
        {
            Console.WriteLine($"[Sim.Diag] failed: {diagEx.Message}");
        }

        await RunConfigAsync(config!, fastRun, cancellation);
    }

    /// <summary>
    /// Shared runner execution used by both the port-moment path
    /// (<see cref="RunSimulationAsync"/>) and the Workbench testbench path
    /// (<see cref="RunTestbenchAsync"/>): creates the runner (Fast/Visual),
    /// wires progress / engine-ready / report / error / completion events,
    /// runs the live-waveform timer, executes <paramref name="config"/>, and
    /// emits perf diagnostics. Extracted verbatim so both entry points share
    /// identical execution + eventing — the simulation behaviour is unchanged.
    /// </summary>
    private async Task RunConfigAsync(SimulationConfig config, bool fastRun, CancellationToken cancellation = default)
    {
        // Dispose previous runner if any. Both run modes use the same
        // event-driven runner; Fast mode only skips the live-waveform timer.
        _simulationRunner?.Dispose();
        var runner = new SimulationRunner();
        _simulationRunner = runner;
        LastRunStopReason = RunStopReason.None;

        // Long-run Phase 2: the previous run's trace goes away with its run (any
        // waveform still holding its archive falls back to the in-memory window),
        // and this run gets a fresh one. Nothing touches disk unless the in-memory
        // history cap actually evicts.
        LastTrace?.Dispose();
        LastTrace = null;
        var trace = _traceStorage?.StartSession();
        LastTrace = trace;

        // Live-update timer: periodically pushes the running SignalHistory
        // out via OnSimulationProgressUpdate so the UI can grow the waveform
        // in real time. Created up here in the closure so OnSimulationEnded
        // can stop it before OnSimulationCompleted fires (keeps the final
        // frame from racing with a trailing tick).
        System.Threading.Timer? progressTimer = null;
        int liveTickInflight = 0;

        // Long-run safety net: stop gracefully (same path as the Stop button)
        // before the trace store or memory runs out. Disposed when the run ends.
        IDisposable? watch = _watchdog?.Watch(trace, reason =>
        {
            LastRunStopReason = reason;
            Console.WriteLine($"[Sim.Watchdog] stopping run: {reason} " +
                $"(heapMB={GC.GetTotalMemory(false) / (1024 * 1024)} traceBytes={trace?.BytesWritten ?? 0})");
            try { OnRunWatchdogStopped?.Invoke(reason); }
            catch (Exception listenerEx)
            {
                // A UI listener must not block the stop; it is reported and the run still stops.
                Console.WriteLine($"[Sim.Watchdog] a stop listener failed: {listenerEx.GetType().Name}: {listenerEx.Message}");
            }
            runner.Stop();
        });

        // Subscribe to runner events and forward them. Important: we fire
        // OnSimulationCompleted whenever *any* signal history exists — even
        // on user-stopped runs (completed=false). That way the user sees a
        // partial waveform of whatever ran, instead of a blank Waveforms tab
        // after they hit Stop mid-simulation.
        _simulationRunner.OnProgressChanged += progress => OnProgressAdvanced?.Invoke(progress);
        _simulationRunner.OnEngineReady += engine =>
        {
            // Hook the spill sink before anything can be evicted.
            trace?.Attach(engine.History);
            OnEngineReady?.Invoke(engine);
        };
        _simulationRunner.OnSimulationEnded += completed =>
        {
            // Stop the live-update timer first so its callback can't race
            // with the final OnSimulationCompleted fire below.
            progressTimer?.Dispose();
            progressTimer = null;
            watch?.Dispose();
            watch = null;

            // Long-run Phase 2: if the history cap evicted anything, spill the
            // in-memory tail too and seal the trace so OnSimulationCompleted
            // consumers can attach the COMPLETE on-disk history. Blocking here (sim
            // thread, run already over) just drains the background writer.
            if (trace != null)
            {
                try { trace.CompleteAsync().GetAwaiter().GetResult(); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Trace] complete failed: {ex.Message}"); }
            }

            OnSimulationEnded?.Invoke(completed);
            var history = _simulationRunner?.Engine?.History;
            if (history != null && history.TotalSamples > 0)
            {
                // SimulationRunner now records stimulus + clock transitions
                // live during its tick loop (via engine.History.RecordChanges
                // on the direct-write set), so the post-run synthesis we
                // used to run here is no longer needed.
                OnSimulationCompleted?.Invoke(history);
            }
        };
        _simulationRunner.OnError += msg => OnSimulationError?.Invoke(msg);
        // Surface VHDL `report` output (testbench self-checks) to subscribers.
        _simulationRunner.OnReport += msg => OnReport?.Invoke(msg);

        // Start the live-update timer just before the run kicks off. The
        // Interlocked guard drops timer fires that arrive while a previous
        // merge is still inflight on the consumer — keeps slow listeners
        // from queueing redundant work.
        //
        // Fast mode SKIPS this timer entirely: no per-200ms history merge / SVG
        // re-render (the "reduced visual effects" half of Fast mode). The cheap
        // OnProgressChanged→OnProgressAdvanced percent above still fires for a
        // progress bar, and the full waveform is built once at the end from
        // OnSimulationCompleted → Editor.OnSimulationDataReady.
        if (!fastRun)
        progressTimer = new System.Threading.Timer(_ =>
        {
            if (Interlocked.Exchange(ref liveTickInflight, 1) == 1) return;
            try
            {
                // Skip the fire entirely while the runner is stopped or
                // paused. Without this the UI thread would still receive
                // (and render) one no-op merge every 200 ms during a long
                // pause, drowning out subsequent button clicks with render
                // work and making Resume / Stop appear unresponsive.
                var runner = _simulationRunner;
                if (runner == null || !runner.IsRunning || runner.IsPaused) return;

                var h = runner.Engine?.History;
                if (h != null && h.TotalSamples > 0)
                    OnSimulationProgressUpdate?.Invoke(h);
            }
            catch (Exception ex)
            {
                // A throwing subscriber must not kill the timer thread: it is logged
                // and the timer keeps ticking (the next interval retries).
                System.Diagnostics.Trace.TraceWarning($"[ProgramBuilder] a progress update failed: {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref liveTickInflight, 0);
            }
        }, null, ProgressUpdateIntervalMs, ProgressUpdateIntervalMs);

        var perfSw = System.Diagnostics.Stopwatch.StartNew();
        int gen2Start = GC.CollectionCount(2);
        try
        {
            // Run on current async context (caller should be on background/UI thread)
            await _simulationRunner.RunAsync(config, cancellation);
        }
        finally
        {
            // Perf diagnostic (surfaces in /logs): the instants the event-driven runner visited.
            perfSw.Stop();
            int? visited = _simulationRunner?.VisitedInstants;
            var pct = visited.HasValue ? $" visitedInstants={visited}" : string.Empty;
            // Memory signal: a long run that balloons the (uncapped) SignalHistory
            // triggers gen2 GCs — and, under memory pressure, a MacCatalyst WebView
            // reload — which reads as the UI "fully refreshing / crashing" every few
            // seconds. samples = total recorded transitions (the thing that grows).
            var samples = _simulationRunner?.Engine?.History?.TotalSamples ?? 0;
            var heapMb = GC.GetTotalMemory(false) / (1024 * 1024);
            var gen2 = GC.CollectionCount(2) - gen2Start;
            Console.WriteLine($"[Sim.Perf] mode={(fastRun ? "FAST" : "VISUAL")} " +
                $"elapsed={perfSw.ElapsedMilliseconds}ms durationFs={config?.DurationFs}{pct} " +
                $"samples={samples} heapMB={heapMb} gen2GCs={gen2}");

            // Belt-and-braces: if RunAsync threw before OnSimulationEnded
            // fired, the timer would otherwise leak.
            progressTimer?.Dispose();
            watch?.Dispose();
        }
    }

    /// <summary>
    /// Runs a VHDL testbench (Workbench mode). Unlike the port-moment path,
    /// the testbench supplies its own clock/reset stimulus in VHDL, so no
    /// UI-authored port moments are used. Mirrors the proven headless bench
    /// path (<see cref="Api.HeadlessSimulator"/>): scan all project files,
    /// elaborate the testbench entry point into a flat single-entity source,
    /// parse it, and run it through the shared <see cref="RunConfigAsync"/>.
    /// The design's simulation behaviour is untouched — this only changes
    /// which entity is elaborated and that stimulus comes from VHDL.
    /// </summary>
    /// <param name="projectBasePath">Absolute project root (holds the .vhd files on disk).</param>
    /// <param name="testbenchRelativePath">Project-relative path of the chosen testbench file.</param>
    /// <param name="totalNs">Total simulated time in nanoseconds (exact: a <see cref="TimeSpan"/> only holds 100 ns steps).</param>
    /// <param name="systemClockMhz">Effective system clock frequency (MHz) for this run.</param>
    /// <param name="fastRun">When true, runs without per-tick throttling for maximum speed.</param>
    /// <exception cref="DesignLoadException">
    /// The testbench's load failed (analysis, elaboration, no entity): nothing ran; its diagnostics are the problems to show.
    /// </exception>
    public async Task RunTestbenchAsync(
        string projectBasePath,
        string testbenchRelativePath,
        long totalNs,
        int systemClockMhz = 50,
        bool fastRun = false)
    {
        if (string.IsNullOrWhiteSpace(projectBasePath) || !Directory.Exists(projectBasePath))
            throw new InvalidOperationException("Project directory not found for testbench run.");
        if (string.IsNullOrWhiteSpace(testbenchRelativePath))
            throw new InvalidOperationException("No testbench file selected.");

        var tbPath = Path.Combine(
            new[] { projectBasePath }
                .Concat(testbenchRelativePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
                .ToArray());
        if (!File.Exists(tbPath))
            throw new InvalidOperationException($"Testbench file not found: {testbenchRelativePath}");

        var frontend = Frontends.ForPath(tbPath);
        var sources = frontend.DiscoverSources(projectBasePath);

        // Resolve library `use` clauses across the project (same as a build).
        var libraries = await PrepareLibrariesAsync(sources, _cts.Token).ConfigureAwait(false);

        // Clean state, scan every project source, parse the chosen testbench to
        // discover its entity name (so we don't rely on the file name).
        var probe = frontend.LoadDesign(RequestFor(sources, tbPath, libraries) with { Progress = _progress });
        // A failure of the testbench's load is a failed compilation, not a failure of the run (UI queue M2).
        DesignLoadException LoadFailed(Exception failure) => DesignLoadException.Of(tbPath, probe.SourceText, probe.Diagnostics, failure);
        void ThrowIfLoadFailed(Action check)
        {
            try { check(); }
            catch (Exception ex) when (ex is not OperationCanceledException) { throw LoadFailed(ex); }
        }
        ThrowIfLoadFailed(probe.ThrowIfFailed);
        var tbName = (probe.TopUnit ?? probe.Units.FirstOrDefault())?.Name
            ?? throw LoadFailed(new InvalidOperationException("The selected testbench has no entity with an architecture."));

        // Elaborate: inline the DUT instantiations into one flat design (in memory — nothing is written to the user's project tree).
        var unit = Flattened(frontend, probe, tbName, "testbench", sources.Count, LoadFailed);
        ThrowIfLoadFailed(unit.ThrowIfFailed);
        if (unit.Units.Count == 0)
            throw LoadFailed(new InvalidOperationException("Testbench produced no entities."));
        var entity = frontend.PickTop(unit.Units, tbName)
            ?? throw LoadFailed(new InvalidOperationException("No testbench entity with architecture found."));

        // Testbench drives its own clock/reset in VHDL → no UI port moments.
        var config = StimulusBuilder.BuildConfig(
            entity.Design, portMoments: null,
            totalNs: totalNs,
            systemClockMhz: systemClockMhz,
            sourceName: tbPath);

        Console.WriteLine($"[Sim.TB] entity={entity.Name} durationFs={config.DurationFs} " +
            $"clocks={config.Clocks.Count} stimuli={config.Stimuli.Count}");

        await RunConfigAsync(config, fastRun);
    }

    /// <summary>
    /// <paramref name="load"/>'s text with the instances under <paramref name="top"/> inlined (in memory), in the load's
    /// own scan (packages, generic packages, entities: what elaboration reads, v3.2.7 C1/C3); its own text when there is
    /// nothing to inline (a single file). On a multi-file design an elaboration that throws stops the run with
    /// <paramref name="failed"/>'s exception — simulating the top alone would show instances that never move (all zeros,
    /// v3.2.4 J); on a single file its own text runs and the console says what failed.
    /// </summary>
    private ParsedUnit Flattened(IHdlFrontend frontend, DesignResult load, string top, string what, int sourceCount, Func<Exception, Exception> failed)
    {
        var unit = load.Unit!;
        try
        {
            unit = frontend.Flatten(load, top, _cts.Token) ?? unit;
        }
        catch (Exception elabEx) when (sourceCount > 1)
        {
            throw failed(new InvalidOperationException(
                $"the {what} \"{top}\" could not be elaborated with the project's {sourceCount} files: {elabEx.Message}", elabEx));
        }
        catch (Exception elabEx)
        {
            Console.Error.WriteLine($"[Sim] elaboration of '{top}' failed ({elabEx.GetType().Name}: {elabEx.Message}); its own text is simulated");
        }
        return unit;
    }

    /// <summary>Pauses the running simulation.</summary>
    public void PauseTimer()
    {
        if (_simulationRunner?.IsRunning == true)
            _simulationRunner.Pause();
    }
    /// <summary>
    /// Resumes the paused simulation: the runner, and its engine when a breakpoint paused
    /// it (every resume control — run bar, sidebar — goes through here).
    /// </summary>
    public void ContinueTimer()
    {
        if (_simulationRunner?.IsPaused == true)
            _simulationRunner.Resume();
        if (_simulationRunner?.Engine is { IsPaused: true } engine)
            engine.Resume();
    }
    /// <summary>Stops the running simulation.</summary>
    public void StopTimer()
    {
        if (_simulationRunner?.IsRunning == true)
            _simulationRunner.Stop();
    }
    /// <summary>
    /// Releases the resources used by the <see cref="ProgramBuilder"/> class.
    /// Unsubscribes from all events and disposes managed resources.
    /// </summary>
    public void Dispose()
    {
        // Unsubscribe from the ProgressReporter events
        _progress.ProgressChanged -= OnInterpreterProgressChanged;
        _progress.ErrorOccurred -= OnInterpreterError;
        _progress.Completed -= OnInterpreterCompleted;
        _progress.CancellationRequested -= OnInterpreterCancellationRequested;

        _simulationRunner?.Dispose();
        LastTrace?.Dispose(); // deletes the last run's trace file
        LastTrace = null;
        _cts.Cancel();
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}