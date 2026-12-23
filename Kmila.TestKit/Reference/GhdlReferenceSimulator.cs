using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Kmila.Frontend;

namespace Kmila.TestKit.Reference;

/// <summary>
/// GHDL 6 as the VHDL reference: <c>-a</c> on the sources in order, then
/// <c>--elab-run</c> on the top with <c>--vcd</c> and <c>--stop-time</c>, all with
/// <c>-fsynopsys -frelaxed</c>. Works in <c>%TEMP%/kmila-bench/&lt;guid&gt;</c>,
/// deleted afterwards.
/// </summary>
public sealed partial class GhdlReferenceSimulator : IReferenceSimulator, IReferenceSynthesizer
{
    private readonly string _ghdl;

    /// <summary>Uses <paramref name="ghdlPath"/> (default: <c>ghdl</c> on the PATH).</summary>
    public GhdlReferenceSimulator(string ghdlPath = "ghdl") { _ghdl = ghdlPath; }

    /// <inheritdoc cref="IReferenceSimulator.Language" />
    public HdlLanguage Language => HdlLanguages.Vhdl;

    /// <inheritdoc />
    public string ToolName => "ghdl";

    /// <inheritdoc />
    public Task<(string? Verilog, string Log)> SynthVerilogAsync(IReadOnlyList<string> sources, string top, CancellationToken ct = default) =>
        SynthAsync(sources, top, "verilog", ct);

    /// <inheritdoc />
    public Task<(string? Raw, string Log)> SynthRawAsync(IReadOnlyList<string> sources, string top, CancellationToken ct = default) =>
        SynthAsync(sources, top, "raw", ct);

    /// <inheritdoc />
    public async Task<(bool Installed, string Version)> VersionAsync(CancellationToken ct = default)
    {
        try
        {
            var (rc, output, errors) = await ExecAsync(new[] { "--version" }, ".", ct);
            return (rc == 0, (output + errors).Split('\n').FirstOrDefault()?.Trim() ?? "");
        }
        catch (System.ComponentModel.Win32Exception) { /* GHDL is not installed: reported as unavailable */ return (false, ""); }
    }

    /// <inheritdoc />
    public async Task<ReferenceRun> RunAsync(ReferenceRequest request, CancellationToken ct = default)
    {
        string work = Path.Combine(Path.GetTempPath(), "kmila-bench", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            var log = new StringBuilder();
            string[] common = Common(request.Standard);
            // One analysis in the given order (dependencies first), then elaborate and run.
            int rc = await AnalyzeAsync(request.Sources, common, work, log, ct);
            if (rc != 0) return new ReferenceRun(false, null, log.ToString(), rc);
            const string Vcd = "golden.vcd";
            rc = await StepAsync(log, work, ct, ["--elab-run", .. common, request.Top, $"--vcd={Vcd}", $"--stop-time={request.DurationNs}ns"]);
            string path = Path.Combine(work, Vcd);
            string? vcd = File.Exists(path) ? File.ReadAllText(path) : null;
            return new ReferenceRun(rc == 0 && vcd != null, vcd, log.ToString(), rc);
        }
        finally
        {
            DeleteWork(work);
        }
    }

    /// <summary>
    /// GHDL's synthesis of <paramref name="top"/> from <paramref name="sources"/> (analysed in
    /// order) in <paramref name="format"/> (<c>ghdl synth --out=raw</c> — the register oracle,
    /// <c>SimulatorBench ffcheck</c> — or <c>verilog</c>, what yosys maps to LUTs for
    /// <c>SimulatorBench lutcheck</c>), or null when GHDL cannot synthesize it (a testbench, an
    /// unsupported construct); <paramref name="log"/> says why.
    /// </summary>
    private async Task<(string? Raw, string Log)> SynthAsync(IReadOnlyList<string> sources, string top, string format = "raw", CancellationToken ct = default)
    {
        string work = Path.Combine(Path.GetTempPath(), "kmila-bench", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            var log = new StringBuilder();
            string[] common = Common(null);
            if (await AnalyzeAsync(sources, common, work, log, ct) != 0) return (null, log.ToString());
            // The netlist is the standard output alone: GHDL's notes (`found RAM "t"`) go to the log (v3.2.8 L3; before, they
            // ended the Verilog and yosys failed on them).
            var (rc, output, notes) = await ExecAsync(["synth", .. common, $"--out={format}", top], work, ct);
            log.Append(notes);
            return rc == 0 ? (output, log.ToString()) : (null, log.Append(output).ToString());
        }
        finally
        {
            DeleteWork(work);
        }
    }

    /// <summary>
    /// GHDL rejects a time literal without the space (<c>10ns</c>, legal in
    /// other tools) under every <c>--std</c> and has no flag to relax it, so the
    /// copy GHDL analyzes gets <c>10 ns</c>. Same meaning; the case's sources and
    /// what Kmila reads stay untouched. A number glued to an identifier
    /// (<c>clk_10ns</c>) is not a literal and is left alone.
    /// </summary>
    public static string SpaceTimeUnits(string text) => UnitWithoutSpace().Replace(text, "$1 $2");

    [GeneratedRegex(@"(?<![\w.])(\d+(?:\.\d+)?)(fs|ps|ns|us|ms|sec|min|hr)\b", RegexOptions.IgnoreCase)]
    private static partial Regex UnitWithoutSpace();

    /// <summary>
    /// Removes a run's work directory. Best effort: a leftover under the system temporary
    /// folder is harmless, so a failure is reported on stderr and the run's result stands.
    /// </summary>
    private static void DeleteWork(string work)
    {
        try { Directory.Delete(work, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[ghdl] could not delete the work directory {work}: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>The options every GHDL step takes (VHDL-2008 unless the case says otherwise).</summary>
    private static string[] Common(string? standard) => [$"--std={standard ?? "08"}", "-fsynopsys", "-frelaxed"];

    /// <summary>Copies <paramref name="sources"/> into <paramref name="work"/> (time literals spaced) and analyses them in order.</summary>
    private async Task<int> AnalyzeAsync(IReadOnlyList<string> sources, string[] common, string work, StringBuilder log, CancellationToken ct)
    {
        var copies = new List<string>(sources.Count);
        foreach (var src in sources)
        {
            string copy = Path.Combine(work, Path.GetFileName(src));
            File.WriteAllText(copy, SpaceTimeUnits(File.ReadAllText(src)));
            copies.Add(Path.GetFileName(copy));
        }
        return await StepAsync(log, work, ct, ["-a", .. common, .. copies]);
    }

    private async Task<int> StepAsync(StringBuilder log, string work, CancellationToken ct, string[] args)
    {
        var (rc, output, errors) = await ExecAsync(args, work, ct);
        output += errors;
        log.AppendLine("$ ghdl " + string.Join(' ', args)).AppendLine(output);
        return rc;
    }

    private async Task<(int Rc, string Output, string Errors)> ExecAsync(IEnumerable<string> args, string workDir, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _ghdl,
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        return (p.ExitCode, await stdout, await stderr);
    }
}
