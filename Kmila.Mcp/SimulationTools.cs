using System.ComponentModel;
using System.Globalization;
using Kmila.CLI.Simulation;
using Kmila.CLI.Tui;
using Kmila.Shared.Models;
using Kmila.Shared.Services;
using ModelContextProtocol.Server;

namespace Kmila.Mcp;

/// <summary>
/// The tools that run a design, as <c>kmila sim</c>: a run's summary (assertions, final values, the run's notices)
/// and the values of one signal over a window. The last run is kept, so asking for several signals of the same run
/// does not run it again (a change to any of its files, or to an option, runs it again).
/// </summary>
[McpServerToolType]
public sealed class SimulationTools
{
    /// <summary>A signal at the end of the run.</summary>
    public sealed record SignalSummary(string Name, int Width, string? FinalValue, int Changes);

    /// <summary>One assertion's outcome.</summary>
    public sealed record AssertionInfo(bool Passed, string Signal, long TimeNs, string Expected, string Actual);

    /// <summary>A run's summary.</summary>
    public sealed record SimulationResult(
        string Entity, bool Ok, string? EngineError, double DurationNs, long WallMs, int SignalCount,
        IReadOnlyList<string> Notices, IReadOnlyList<AssertionInfo> Assertions, IReadOnlyList<SignalSummary> Signals,
        string? VcdFile);

    /// <summary>One value change.</summary>
    public sealed record Change(double TimeNs, long TimeFs, string Value);

    /// <summary>A signal's values over a window.</summary>
    public sealed record SignalValues(string Signal, int Width, double FromNs, double ToNs, string? ValueAtStart,
        IReadOnlyList<Change> Changes, bool Truncated, string? Note);

    // The run options both tools take (one text each, so an agent reads the same help in both).
    private const string RunTop = "The file with the design's top entity (absolute, or relative to the server's working folder).";
    private const string RunFiles = "Other sources (components, packages).";
    private const string RunEntity = "The top entity's name; default: the top file's.";
    private const string RunDuration = "Simulated time, with a unit: 1000ns, 2us, 500ps. Default 1000ns.";
    private const string RunTestbench = "A testbench file that drives the design (its processes, waits and asserts run verbatim).";
    private const string RunStimuli = "Input changes without a testbench: port@time=value, e.g. rst@0ns=1, rst@20ns=0, a@40ns=0x3.";
    private const string RunClocks = "Clocks to drive on input ports: port[:period], e.g. clk:20ns or clk:50MHz (no period: the system clock).";
    private const string RunClockMhz = "System clock in MHz (default: the FPGA's, else 50).";
    private const string RunFpga = "FPGA model (kmila_list_fpgas); sets the default clock.";

    [McpServerTool(Name = "kmila_simulate", Destructive = false)]
    [Description("Simulates a design as `kmila sim` and returns a summary: whether it ran cleanly (an engine error says where, as GHDL would), the notices about forms GHDL rejects, each assertion's outcome, and each signal's final value and number of changes. With a testbench, the testbench drives the design verbatim; otherwise the inputs come from stimuli and declared clocks. kmila_signal_values reads the waves of this same run.")]
    public static Task<SimulationResult> Simulate(
        [Description(RunTop)] string topFile,
        [Description(RunFiles)] string[]? files = null,
        [Description(RunEntity)] string? entity = null,
        [Description(RunDuration)] string duration = "1000ns",
        [Description(RunTestbench)] string? testbench = null,
        [Description(RunStimuli)] string[]? stimuli = null,
        [Description(RunClocks)] string[]? clocks = null,
        [Description(RunClockMhz)] int? clockMhz = null,
        [Description(RunFpga)] string? fpga = null,
        [Description("Checks on the run: signal@time=value, e.g. q@100ns=1 or cnt@1us=0x5.")] string[]? assertions = null,
        [Description("Also write the run's waves as VCD to this file (for a waveform viewer).")] string? vcdFile = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(async () =>
        {
            var run = await RunCache.RunAsync(new RunOptions(topFile, files, entity, duration, testbench, stimuli, clocks, clockMhz, fpga))
                .ConfigureAwait(false);

            var checks = new List<AssertionChecker.Result>();
            if (assertions is { Length: > 0 })
            {
                // An unknown signal is the agent's mistake: say which ones the run has instead of failing the check.
                foreach (var token in assertions) run.Track(AssertionChecker.Parse(token).Signal);
                checks = AssertionChecker.Evaluate(run.Waves, assertions);
            }

            string? written = null;
            if (!string.IsNullOrWhiteSpace(vcdFile))
            {
                written = Path.GetFullPath(vcdFile);
                try { await File.WriteAllTextAsync(written, run.Result.History.ExportToVcd(run.Result.Entity), cancellationToken).ConfigureAwait(false); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw ToolErrors.Usage($"the run worked but its VCD could not be written to '{written}': {ex.Message}");
                }
            }

            var result = run.Result;
            return new SimulationResult(
                result.Entity, result.EngineError is null && checks.All(c => c.Passed), result.EngineError,
                result.DurationFs / (double)WaveModel.FsPerNs, result.DurationMs, result.SignalCount, result.Notices,
                [.. checks.Select(c => new AssertionInfo(c.Passed, c.Signal, c.TimeNs, c.Expected, c.Actual))],
                [.. run.Waves.Signals.Select(s => new SignalSummary(s.Name, s.Width,
                    s.Transitions.Count == 0 ? null : Shown(s.Transitions[^1].Value, s.Width), s.Transitions.Count))],
                written);
        }, cancellationToken);

    [McpServerTool(Name = "kmila_signal_values", ReadOnly = true)]
    [Description("The values of one signal of a run over a time window: its value at the start and every change inside. Takes the same run options as kmila_simulate; the last run is reused when nothing changed (files and options), so reading several signals runs once.")]
    public static Task<SignalValues> SignalValuesOf(
        [Description("The signal: its name (cnt), its path (dut.u_mid.cnt) or as kmila_simulate lists it (dut.u_mid.cnt[7:0]).")] string signal,
        [Description(RunTop)] string topFile,
        [Description("Window start, with a unit (default 0ns).")] string from = "0ns",
        [Description("Window end, with a unit (default: the end of the run).")] string? to = null,
        [Description("At most this many changes (default 1000); a narrower window shows the rest.")] int maxChanges = 1000,
        [Description(RunFiles)] string[]? files = null,
        [Description(RunEntity)] string? entity = null,
        [Description(RunDuration)] string duration = "1000ns",
        [Description(RunTestbench)] string? testbench = null,
        [Description(RunStimuli)] string[]? stimuli = null,
        [Description(RunClocks)] string[]? clocks = null,
        [Description(RunClockMhz)] int? clockMhz = null,
        [Description(RunFpga)] string? fpga = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(async () =>
        {
            var run = await RunCache.RunAsync(new RunOptions(topFile, files, entity, duration, testbench, stimuli, clocks, clockMhz, fpga))
                .ConfigureAwait(false);
            var track = run.Track(signal);
            long fromFs = DurationParser.ParseInstantNs(from) * WaveModel.FsPerNs;
            long toFs = to is null ? Math.Max((long)run.Result.DurationFs, run.Waves.MaxTimeFs) : DurationParser.ParseInstantNs(to) * WaveModel.FsPerNs;
            if (toFs < fromFs) throw ToolErrors.Usage($"the window ends ({to}) before it starts ({from})");
            if (maxChanges < 1) throw ToolErrors.Usage($"maxChanges must be at least 1 (got {maxChanges})");

            var inside = track.Transitions.Where(t => t.TimeFs > fromFs && t.TimeFs <= toFs).ToList();
            bool truncated = inside.Count > maxChanges;
            var shown = inside.Take(maxChanges).Select(t => new Change(t.TimeFs / (double)WaveModel.FsPerNs, t.TimeFs, Shown(t.Value, track.Width))).ToList();
            string? note = truncated
                ? $"{inside.Count} changes in the window; the first {maxChanges} are shown (up to {shown[^1].TimeNs.ToString(CultureInfo.InvariantCulture)} ns): narrow the window or raise maxChanges for the rest"
                : null;
            var start = track.ValueAtFs(fromFs);
            return new SignalValues(track.Name, track.Width, fromFs / (double)WaveModel.FsPerNs, toFs / (double)WaveModel.FsPerNs,
                start is null ? null : Shown(start, track.Width), shown, truncated, note);
        }, cancellationToken);

    // A bus as hex (raw when it holds x/z/u), a scalar as written: as the terminal viewer shows it.
    private static string Shown(string value, int width) => width > 1 ? WaveformRenderer.FormatBus(value, width) : value;
}
