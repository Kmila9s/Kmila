using Kmila.CLI.Cli;
using Kmila.CLI.Simulation;

namespace Kmila.CLI.Commands;

/// <summary>
/// Implements <c>kmila fit</c> — estimate a design's resource usage and (with
/// <c>--fpga</c>) compare it to the device's capacity. Reuses the synthesis-based
/// <see cref="Interpreter.Synthesis.ResourceEstimator"/> + the device specs via
/// <see cref="FpgaResolver"/>; the used-vs-available math lives in
/// <see cref="ResourceReport"/>.
/// </summary>
public static class FitCommand
{
    /// <summary>Estimates resources and prints a utilization table.</summary>
    public static Task<int> RunAsync(string[] args)
    {
        var p = new ArgParser(args, "quiet", "q", "help", "h");
        if (p.Has("help", "h"))
        {
            Console.WriteLine(HelpText.Fit());
            return Task.FromResult(0);
        }

        if (!SynthCommand.TopFile(p, out var top, out var extras, out var err))
        {
            Console.Error.WriteLine($"kmila fit: {err}");
            return Task.FromResult(64);
        }

        var fpga = p.Get("fpga");
        Kmila.Shared.Models.FPGAResources? device = null;
        Interpreter.Synthesis.FabricProfile? fabric = null;
        string? deviceName = null;
        if (!string.IsNullOrWhiteSpace(fpga))
        {
            if (string.Equals(fpga, "list", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(string.Join(Environment.NewLine, FpgaResolver.KnownModels()));
                return Task.FromResult(0);
            }
            var spec = FpgaResolver.Load(fpga);
            if (spec == null)
            {
                Console.Error.WriteLine($"kmila fit: unknown FPGA '{fpga}'. Use `--fpga list`.");
                return Task.FromResult(1);
            }
            device = spec.Resources;
            try { fabric = spec.FabricProfile(); }
            catch (InvalidOperationException ex)
            {
                Console.Error.WriteLine($"kmila fit: {ex.Message}");
                return Task.FromResult(1);
            }
            deviceName = fpga;
        }

        // The whole design mapped to the device's fabric (Services.FitService, shared with the MCP connector).
        Services.FitReport report;
        try { report = Services.FitService.Estimate(top, extras, p.Get("entity", "top"), fabric, device); }
        catch (Exception ex) { CliError.Write("fit", ex, top); return Task.FromResult(1); }
        foreach (var d in report.HierarchyDiagnostics)
            Console.Error.WriteLine($"kmila fit: {d.Format(top)}");
        if (report.Failure is { } failure)
        {
            Console.Error.WriteLine($"kmila fit: {failure.Message}");
            return Task.FromResult(1);
        }

        var rows = report.Rows;
        Console.Out.WriteLine(ResourceReport.Format(rows, report.Entity, deviceName));

        bool over = ResourceReport.AnyOverBudget(rows);
        if (over && !p.Has("quiet", "q"))
            Console.Error.WriteLine("[fit] design EXCEEDS the selected device budget");
        return Task.FromResult(over ? 1 : 0);
    }
}
