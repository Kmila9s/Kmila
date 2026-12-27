using Kmila.Shared.Services;
using Interpreter.Engine;
using Interpreter.Vhdl.Analysis;

namespace Kmila.CLI.Simulation;

/// <summary>
/// Runs a VHDL <b>testbench</b> against a design headlessly, capturing its
/// <c>report</c> output. Reuses the shared <see cref="ProgramBuilder"/> testbench
/// path (<c>RunTestbenchAsync</c> + <c>OnReport</c>/<c>OnSimulationCompleted</c>),
/// the same one the editor uses — the testbench supplies its own clock/reset, so
/// no port-moment stimulus is needed. Returns a <see cref="SimRunResult"/> so the
/// rest of the CLI (output formats, assertions) works unchanged.
/// </summary>
public static class TestbenchRunner
{
    /// <summary>
    /// Stages the design + testbench into a temp project and runs the testbench.
    /// </summary>
    /// <param name="topFile">The design under test (absolute path).</param>
    /// <param name="extraFiles">Additional design sources.</param>
    /// <param name="testbenchFile">The <c>*_tb.vhd(l)</c> testbench (absolute path).</param>
    /// <param name="totalNs">Simulated duration in ns.</param>
    /// <param name="systemClockMhz">System clock in MHz (for the engine's clock math).</param>
    /// <param name="board">The board, where the host has one (kmila-mcp): its blocks library as implicit sources (P26).</param>
    public static async Task<SimRunResult> RunAsync(
        string topFile, IReadOnlyList<string> extraFiles, string testbenchFile,
        long totalNs, int systemClockMhz, Kmila.Shared.Services.Board.IBoardHost? board = null)
    {
        if (!File.Exists(testbenchFile))
            throw new FileNotFoundException($"testbench not found: {testbenchFile}");

        var dir = Path.Combine(Path.GetTempPath(), "kmila-cli-tb", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);

        // Engine chatter → capture so piped stdout stays clean.
        var originalOut = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(captured);
        try
        {
            void Stage(string src)
            {
                if (!File.Exists(src)) throw new FileNotFoundException($"source file not found: {src}");
                File.Copy(src, Path.Combine(dir, Path.GetFileName(src)), overwrite: true);
            }
            Stage(topFile);
            foreach (var f in extraFiles) Stage(f);
            var tbName = Path.GetFileName(testbenchFile);
            Stage(testbenchFile);

            var log = new List<string>();
            SignalHistory? history = null;
            string? buildError = null;

            using var builder = new ProgramBuilder(board: board);
            builder.OnReport += msg => log.Add($"[report] {msg}");
            builder.OnBuildError += (msg, det) => buildError ??= string.IsNullOrEmpty(det) ? msg : $"{msg}: {det}";
            builder.OnSimulationError += msg => log.Add($"[engine] {msg}");
            builder.OnSimulationCompleted += h => history = h;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            await builder.RunTestbenchAsync(dir, tbName, totalNs,
                systemClockMhz > 0 ? systemClockMhz : 50);
            sw.Stop();

            history ??= builder.SimulationHistory;
            if (history == null)
                throw new InvalidOperationException(
                    buildError ?? builder.LastRunError ?? "testbench produced no signal history (check the testbench/design).");

            return new SimRunResult
            {
                Entity = Path.GetFileNameWithoutExtension(tbName),
                History = history,
                DurationFs = (ulong)totalNs * (ulong)Interpreter.Ir.IrTime.FsPerNs,
                DurationMs = sw.ElapsedMilliseconds,
                SignalCount = history.SignalCount,
                Log = log,
                EngineConsole = captured.ToString(),
                EngineError = builder.LastRunError,
            };
        }
        finally
        {
            Console.SetOut(originalOut);
            // The temporary project folder: a leftover in the temp folder is harmless.
            try { Directory.Delete(dir, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
