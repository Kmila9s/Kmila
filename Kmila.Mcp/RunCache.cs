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

/// <summary>A finished run: the engine's result, the waves read from it, and its dump as read (to find a signal as an agent names it).</summary>
internal sealed record Run(SimRunResult Result, WaveModel Waves, Kmila.Shared.Services.Vcd.VcdDocument Vcd);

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

        var moments = Stimuli(options.Stimuli ?? []);
        List<ClockSpec> clocks = [.. (options.Clocks ?? []).Select(Clock)];
        var device = string.IsNullOrWhiteSpace(options.Fpga) ? null : ToolErrors.Fpga(options.Fpga);
        int clock = options.ClockMhz is > 0 ? options.ClockMhz.Value : device?.Clocking?.GetDefaultSimClockMhz() ?? 50;

        SimRunResult result;
        try
        {
            result = testbench is not null
                ? await TestbenchRunner.RunAsync(top, extras, testbench, totalNs, clock).ConfigureAwait(false)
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
                }).ConfigureAwait(false);
        }
        catch (Exception ex) { throw ToolErrors.From(ex, top); }

        string vcd = result.History.ExportToVcd(result.Entity);
        var run = new Run(result, WaveModel.FromVcd(vcd), Kmila.Shared.Services.Vcd.VcdReader.Parse(vcd));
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

    // port@time=value tokens as per-port, time-sorted moments; the same rules as `kmila sim --stimulus`
    // (Kmila.CLI SimCommand; engine queue M13 asks for one shared core).
    private static List<PortMomentConfiguration> Stimuli(IReadOnlyList<string> tokens)
    {
        var byPort = new Dictionary<string, PortMomentConfiguration>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in tokens)
        {
            var (port, timeNs, value) = DurationParser.ParseStimulus(token);
            if (!byPort.TryGetValue(port, out var moments))
                byPort[port] = moments = new PortMomentConfiguration { PortName = port };
            moments.Values.Add(new PortMomentValue { Time = timeNs, TimeScale = "NS", Value = value });
        }
        foreach (var moments in byPort.Values) moments.Values.Sort((a, b) => a.Time.CompareTo(b.Time));
        return [.. byPort.Values];
    }

    // port[:period]: a time (20ns) or a frequency (50MHz); none = the system clock. As `kmila sim --clock`.
    private static ClockSpec Clock(string spec)
    {
        int colon = spec.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0) return new ClockSpec(spec.Trim());
        string port = spec[..colon].Trim(), period = spec[(colon + 1)..].Trim();
        if (port.Length == 0) throw new FormatException($"invalid clock '{spec}' (use port[:20ns|:50MHz])");
        if (period.EndsWith("mhz", StringComparison.OrdinalIgnoreCase)
            && double.TryParse(period[..^3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double mhz) && mhz > 0)
            return new ClockSpec(port, 1_000.0 / mhz);
        return new ClockSpec(port, DurationParser.ParseToNs(period));
    }
}
