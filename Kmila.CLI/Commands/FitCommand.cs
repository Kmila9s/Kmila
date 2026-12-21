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

        DesignLoader.Loaded loaded;
        try { loaded = DesignLoader.Load(top, extras, p.Get("entity", "top")); }
        catch (Exception ex) { CliError.Write("fit", ex, top); return Task.FromResult(1); }
        using var sandbox = loaded;

        // The whole design: a structural top (its logic in port-mapped children) counts its
        // subtree, each child specialized by its generic map, mapped to the device's fabric
        // (LUT inputs, flip-flop pins, block RAM, multipliers; the generic profile without --fpga).
        // The hierarchy of the load itself: the sources are scanned once (v3.3.1 A2, S6).
        var hierarchy = Kmila.Frontend.DesignHierarchy.Of(loaded.Result, fabric);
        foreach (var d in hierarchy.Diagnostics)
            Console.Error.WriteLine($"kmila fit: {d.Format(top)}");
        Interpreter.Synthesis.ResourceUsage res;
        try { res = hierarchy.HierarchicalOf(loaded.Top.Design); }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"kmila fit: the resources of '{loaded.Top.Name}' could not be estimated: {ex.Message}");
            return Task.FromResult(1);
        }

        var rows = ResourceReport.Build(res, device);
        Console.Out.WriteLine(ResourceReport.Format(rows, loaded.Top.Name, deviceName));

        bool over = ResourceReport.AnyOverBudget(rows);
        if (over && !p.Has("quiet", "q"))
            Console.Error.WriteLine("[fit] design EXCEEDS the selected device budget");
        return Task.FromResult(over ? 1 : 0);
    }
}
