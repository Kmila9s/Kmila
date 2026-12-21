using System.ComponentModel;
using Kmila.CLI.Simulation;
using Kmila.Frontend;
using ModelContextProtocol.Server;
using Sev = Parser.Models.DiagnosticSeverity;

namespace Kmila.Mcp;

/// <summary>
/// The tools that read designs without running them: what a folder holds, the diagnostics of a check (as
/// <c>kmila check</c>) and the resources a design takes (as <c>kmila fit</c>).
/// </summary>
[McpServerToolType]
public sealed class DesignTools
{
    /// <summary>A design unit of a file.</summary>
    public sealed record UnitInfo(string Name, bool HasBody, int Ports);

    /// <summary>One HDL file of a folder and its units, or why it does not parse.</summary>
    public sealed record DesignFile(string File, IReadOnlyList<UnitInfo> Units, string? Error);

    /// <summary>One diagnostic, located.</summary>
    public sealed record DiagnosticInfo(string File, int Line, int Column, string Severity, string? Code, string Message, string Text);

    /// <summary>The outcome of a check.</summary>
    public sealed record CheckResult(bool Ok, int Errors, int Warnings, int Infos, IReadOnlyList<DiagnosticInfo> Diagnostics);

    /// <summary>One resource row: used against what the device has.</summary>
    public sealed record ResourceRow(string Resource, double Used, int? Available, double? Fraction, string Status);

    /// <summary>The resources of a design.</summary>
    public sealed record ResourceResult(string Entity, string? Fpga, bool OverBudget, IReadOnlyList<ResourceRow> Rows, IReadOnlyList<string> Notes);

    [McpServerTool(Name = "kmila_list_designs", ReadOnly = true, Idempotent = true)]
    [Description("Lists the HDL source files under a folder (dot folders such as .git are skipped) and the design units each declares: name, whether it has a body (architecture), and its port count. A file that does not parse says why.")]
    public static Task<IReadOnlyList<DesignFile>> ListDesigns(
        [Description("Folder to look in; relative paths are from the server's working folder. Default: the working folder.")] string? folder = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.Run<IReadOnlyList<DesignFile>>(() =>
        {
            var root = Path.GetFullPath(string.IsNullOrWhiteSpace(folder) ? "." : folder);
            if (!Directory.Exists(root))
                throw ToolErrors.Usage($"folder not found: '{root}'");
            var files = HdlFilesUnder(root).ToList();
            if (files.Count == 0) return [];
            var analyzed = Frontends.ForSources(files).AnalyzeEach(files);
            return [.. analyzed.Select(a => new DesignFile(
                Path.GetRelativePath(root, a.File).Replace('\\', '/'),
                [.. a.Unit.Units.Select(u => new UnitInfo(u.Name, u.HasBody, u.PortCount))],
                a.Unit.Error is { } error ? Parser.Models.Diagnostic.Describe(error, a.File, a.Unit.Source) : null))];
        }, cancellationToken);

    [McpServerTool(Name = "kmila_check", ReadOnly = true, Idempotent = true)]
    [Description("Checks HDL files without simulating, as `kmila check`: parse and lint diagnostics with file, line, column, severity and code. Forms GHDL rejects are errors here (a simulation would run them with a warning). The files are analysed together, so entities and packages of one are seen by the others.")]
    public static Task<CheckResult> Check(
        [Description("The HDL files to check (absolute, or relative to the server's working folder).")] string[] files,
        [Description("Count warnings as a failure (Ok false).")] bool warningsAsErrors = false,
        CancellationToken cancellationToken = default) =>
        ToolGate.Run(() =>
        {
            var paths = ToolErrors.ExistingFiles(files);
            if (paths.Count == 0) throw ToolErrors.Usage("give at least one HDL file");
            IReadOnlyList<(string File, ParsedUnit Unit)> analyzed;
            try { analyzed = Frontends.ForSources(paths).AnalyzeEach(paths); }
            catch (Exception ex) { throw ToolErrors.From(ex, paths[0]); }

            // The same rules as `kmila check` (Kmila.CLI CheckCommand; engine queue M13 asks for one shared core).
            var found = new List<DiagnosticInfo>();
            foreach (var (file, unit) in analyzed)
            {
                var diags = new List<Parser.Models.Diagnostic>(unit.Diagnostics);
                if (unit.Error != null)
                    diags.Add(Parser.Models.Diagnostic.FromAnyException(unit.Error, unit.Source, "PARSE-ERROR"));
                else if (unit.Units.Count == 0)
                    diags.Add(new Parser.Models.Diagnostic { Severity = Sev.Warning, Line = 1, Code = "NO-ENTITY", Message = "no entity was parsed from this file" });
                var name = Path.GetFileName(file);
                foreach (var d in diags.Select(d => d.AsValidated()).OrderBy(d => d.Line).ThenBy(d => d.StartColumn))
                    found.Add(new DiagnosticInfo(file, d.Line, d.StartColumn, d.Severity.ToString(), d.Code, d.Message, d.Format(name)));
            }
            int errors = found.Count(d => d.Severity == nameof(Sev.Error));
            int warnings = found.Count(d => d.Severity == nameof(Sev.Warning));
            return new CheckResult(errors == 0 && !(warningsAsErrors && warnings > 0), errors, warnings,
                found.Count - errors - warnings, found);
        }, cancellationToken);

    [McpServerTool(Name = "kmila_resources", ReadOnly = true, Idempotent = true)]
    [Description("Estimates the FPGA resources a design takes (LUTs, flip-flops, block RAM, multipliers, I/O), as `kmila fit`: the whole hierarchy under the top entity, mapped to the chosen device's fabric, and compared with its capacity. Without an FPGA the generic profile is used and nothing is compared.")]
    public static Task<ResourceResult> Resources(
        [Description("The file with the top entity.")] string topFile,
        [Description("Other sources of the design (components, packages).")] string[]? files = null,
        [Description("The top entity's name; default: the top file's.")] string? entity = null,
        [Description("FPGA model to compare with (see kmila_list_fpgas).")] string? fpga = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.Run(() =>
        {
            var top = ToolErrors.ExistingFiles([topFile]).Single();
            var extras = ToolErrors.ExistingFiles(files ?? []).Where(f => f != top).ToList();
            Kmila.Shared.Models.FPGAResources? device = null;
            Interpreter.Synthesis.FabricProfile? fabric = null;
            if (!string.IsNullOrWhiteSpace(fpga))
            {
                var spec = ToolErrors.Fpga(fpga);
                device = spec.Resources;
                fabric = spec.FabricProfile();
            }

            // The same steps as `kmila fit` (Kmila.CLI FitCommand; engine queue M13 asks for one shared core).
            DesignLoader.Loaded loaded;
            try { loaded = DesignLoader.Load(top, extras, entity); }
            catch (Exception ex) { throw ToolErrors.From(ex, top); }
            using var sandbox = loaded;
            var hierarchy = DesignHierarchy.Of(loaded.Result, fabric);
            Interpreter.Synthesis.ResourceUsage used;
            try { used = hierarchy.HierarchicalOf(loaded.Top.Design); }
            catch (Exception ex)
            {
                throw ToolErrors.Usage($"the resources of '{loaded.Top.Name}' could not be estimated: {ex.Message}");
            }
            var rows = ResourceReport.Build(used, device);
            return new ResourceResult(loaded.Top.Name, fpga, ResourceReport.AnyOverBudget(rows),
                [.. rows.Select(r => new ResourceRow(r.Name, r.Used, r.Available, r.Fraction, r.Status))],
                [.. hierarchy.Diagnostics.Select(d => d.Format(top))]);
        }, cancellationToken);

    [McpServerTool(Name = "kmila_list_fpgas", ReadOnly = true, Idempotent = true)]
    [Description("Lists the FPGA models Kmila knows (for kmila_resources and kmila_simulate).")]
    public static IReadOnlyList<string> ListFpgas() => FpgaResolver.KnownModels();

    // The HDL sources under root, without looking into dot folders (.git, …), in a stable order.
    private static IEnumerable<string> HdlFilesUnder(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        var found = new List<string>();
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            string[] files, dirs;
            try { files = Directory.GetFiles(dir); dirs = Directory.GetDirectories(dir); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[kmila-mcp] could not list '{dir}': {ex.Message}; skipped");
                continue;
            }
            found.AddRange(files.Where(HdlLanguages.IsHdlSource));
            foreach (var d in dirs)
                if (!Path.GetFileName(d).StartsWith('.')) pending.Push(d);
        }
        return found.Order(StringComparer.Ordinal);
    }
}
