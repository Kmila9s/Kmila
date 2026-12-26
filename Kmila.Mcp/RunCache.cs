using Kmila.Frontend;
using Kmila.CLI.Simulation;
using Kmila.CLI.Tui;
using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Interpreter.Engine.Models;

namespace Kmila.Mcp;

/// <summary>What a run is made of, as the tools take it.</summary>
internal sealed record RunOptions(
    string TopFile, string[]? Files, string? Entity, string Duration, string? Testbench,
    string[]? Stimuli, string[]? Clocks, int? ClockMhz, string? Fpga);

/// <summary>A finished run: the engine's result and the waves read from it.</summary>
internal sealed record Run(SimRunResult Result, WaveModel Waves)
{
    /// <summary>
    /// The wave <paramref name="name"/> refers to, as an agent names it: its path, its leaf or as the run lists it
    /// (<see cref="WaveModel.Find"/>, the CLI's rule); a usage error that lists the run's signals when none.
    /// </summary>
    public WaveSignal Track(string name) =>
        Waves.Find(name.Trim())
        ?? throw ToolErrors.Usage($"the run of '{Result.Entity}' has no signal '{name}'; it has: {string.Join(", ", Waves.Signals.Select(s => s.Name))}");
}

/// <summary>
/// Runs a design and keeps the last run: the same options over the same files (path, size and time of each) give
/// the kept run back. Only the tools call it, one at a time (<see cref="ToolGate"/>).
/// </summary>
internal static class RunCache
{
    private static (string Key, Run Run)? _last;

    /// <summary>The run of <paramref name="options"/>, reused when nothing changed since the last one.</summary>
    public static async Task<Run> RunAsync(RunOptions options)
    {
        var top = ToolErrors.ExistingFiles([options.TopFile]).Single();
        var extras = ToolErrors.ExistingFiles(options.Files ?? []).Where(f => f != top).ToList();
        var testbench = string.IsNullOrWhiteSpace(options.Testbench) ? null : ToolErrors.ExistingFiles([options.Testbench]).Single();
        long totalNs = DurationParser.ParseToNs(options.Duration);
        string key = KeyOf(options, totalNs, [top, .. extras, .. testbench is null ? [] : new[] { testbench }]);
        if (_last is { } last && last.Key == key) return last.Run;

        // As `kmila sim --stimulus/--clock` (StimulusParser, v3.3.2 E): ports grouped by the sources' language.
        var moments = StimulusParser.BuildStimuli(options.Stimuli ?? [],
            HdlLanguages.NamesOf(new[] { top }.Concat(extras).Select(HdlLanguages.FromPath).OfType<HdlLanguage>()));
        List<ClockSpec> clocks = [.. (options.Clocks ?? []).Select(StimulusParser.ParseClock)];
        var device = string.IsNullOrWhiteSpace(options.Fpga) ? null : ToolErrors.Fpga(options.Fpga);
        int clock = options.ClockMhz is > 0 ? options.ClockMhz.Value : device?.Clocking?.GetDefaultSimClockMhz() ?? 50;

        SimRunResult result;
        try
        {
            result = testbench is not null
                ? await TestbenchRunner.RunAsync(top, extras, testbench, totalNs, clock, McpBoard.Host).ConfigureAwait(false)
                : await new KmilaSimulationService().RunAsync(new SimRunRequest
                {
                    TopFilePath = top,
                    ExtraFiles = extras,
                    EntryPoint = options.Entity,
                    TotalNs = totalNs,
                    SystemClockMhz = clock,
                    Fpga = options.Fpga,
                    PortMoments = moments,
                    Stimulus = StimulusOptions.Declared(InitialValuePolicy.Lrm, clocks, null),
                    Board = McpBoard.Host,
                }).ConfigureAwait(false);
        }
        catch (Exception ex) { throw ToolErrors.From(ex, top); }

        string vcd = result.History.ExportToVcd(result.Entity);
        var run = new Run(result, WaveModel.FromVcd(vcd));
        _last = (key, run);
        return run;
    }

    // The options and each file's identity (path, size, last write): an edit runs the design again.
    private static string KeyOf(RunOptions options, long totalNs, IEnumerable<string> files) =>
        string.Join('\u001f', new[]
        {
            options.Entity ?? "", totalNs.ToString(System.Globalization.CultureInfo.InvariantCulture), string.Join('\u001e', options.Stimuli ?? []),
            string.Join('\u001e', options.Clocks ?? []), options.ClockMhz?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "",
            options.Fpga ?? "",
        }.Concat(files.Select(f =>
        {
            var info = new FileInfo(f);
            return $"{f}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        })));
}
