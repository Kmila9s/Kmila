using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Vcd;
using Kmila.TestKit.Reference;
using Kmila.TestKit.Runners;

namespace Kmila.TestKit.Cases;

/// <summary>
/// How a case variant is simulated and judged, in one place for every consumer
/// (the bench, the xUnit fixture cases): the reference request, the sources Kmila
/// reads, and Kmila's run of the author's testbench itself (v3.1.9, G86), with every
/// signal of the testbench compared strictly against the reference golden.
/// </summary>
public static class CaseSimulation
{
    /// <summary>The reference simulator's run of the variant's testbench.</summary>
    public static ReferenceRequest Reference(CaseSpec spec, CaseVariant v) =>
        new(v.SourcePaths, v.Top, spec.DurationNs, v.Standard);

    /// <summary>
    /// The golden of a reference run, or why there is none. A case without
    /// <see cref="CaseSpec.ExpectedFailure"/> needs a run without error; one with it needs a
    /// run that failed with that message in its log and still wrote its dump (GHDL exits 1
    /// after dumping up to the instant of the failure).
    /// </summary>
    public static (string? Vcd, string? Problem) Golden(CaseSpec spec, ReferenceRun run)
    {
        if (spec.ExpectedFailure is not { } failure)
            return run.Ok ? (run.Vcd, null) : (null, $"reference exit={run.ExitCode}: {run.LogTail}");
        if (run.ExitCode == 0)
            return (null, $"the case expects the run to end with severity failure \"{failure}\", but the reference ended without error (exit 0)");
        if (!run.Log.Contains(failure, StringComparison.Ordinal))
            return (null, $"the case expects severity failure \"{failure}\", but the reference failed otherwise (exit={run.ExitCode}): {run.LogTail}");
        return run.Vcd is null
            ? (null, $"the reference failed with \"{failure}\" as expected but wrote no dump (exit={run.ExitCode}): {run.LogTail}")
            : (run.Vcd, null);
    }

    /// <summary>
    /// Null when Kmila's <paramref name="error"/> is what the case expects (none, or the
    /// <see cref="CaseSpec.ExpectedFailure"/> message); otherwise what differs.
    /// </summary>
    public static string? UnexpectedError(CaseSpec spec, string? error) => (spec.ExpectedFailure, error) switch
    {
        (null, null) => null,
        (null, _) => $"Kmila failed: {error}",
        (_, null) => $"the case expects the run to end with severity failure \"{spec.ExpectedFailure}\", but Kmila ended without error",
        _ when error.Contains(spec.ExpectedFailure, StringComparison.Ordinal) => null,
        _ => $"the case expects severity failure \"{spec.ExpectedFailure}\", but Kmila reported: {error}",
    };

    /// <summary>Files read verbatim, by name.</summary>
    public static List<SourceFile> Read(IEnumerable<string> paths) =>
        paths.Select(p => new SourceFile(Path.GetFileName(p), File.ReadAllText(p))).ToList();

    /// <summary>Kmila's request for the variant: the author's testbench (<see cref="CaseVariant.Top"/>) as the entry point.</summary>
    public static SimulateRequest Request(CaseSpec spec, CaseVariant v) => new()
    {
        EntryPoint = v.Top,
        TimeScale = spec.TimeScale,
        Duration = spec.DurationNs,
        SystemClockMhz = spec.SystemClockMhz,
        // The cases compare with GHDL: run with its run-time checks (rule 26).
        Strict = true,
    };

    /// <summary>
    /// Kmila simulates the author's testbench (<see cref="CaseVariant.Top"/>, its generic
    /// maps and stimulus as written) over <paramref name="sources"/>, and every signal the
    /// golden dumps, in every scope (v3.3.2 D: the nets inside the instances too), is compared
    /// strictly by its path (nine values, t=0 included).
    /// </summary>
    public static async Task<(SimulateResponse Response, List<SignalDiff> Diff)> RunAsync(
        IKmilaRunner kmila, CaseSpec spec, CaseVariant v, IReadOnlyList<SourceFile> sources, VcdDocument golden)
    {
        var response = await kmila.SimulateAsync(sources, Request(spec, v));
        var diff = WaveformComparer.Compare(golden, VcdReader.Parse(response.Vcd), CompareOptions.Strict(golden.Paths, ignoreT0: false));
        return (response, diff);
    }
}
