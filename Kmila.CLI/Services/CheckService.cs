using Kmila.Frontend;
using Kmila.Shared.Services.Board;
using Parser.Models;

namespace Kmila.CLI.Services;

/// <summary>What <c>kmila check</c> found in one file: its diagnostics as the strict validator reads them (rule 26), in line order.</summary>
/// <param name="File">The file, as given (full path).</param>
/// <param name="Found">False when the file does not exist (no diagnostics then).</param>
/// <param name="Diagnostics">Its diagnostics, validated (<see cref="Diagnostic.AsValidated"/>) and sorted by line and column.</param>
public sealed record FileCheck(string File, bool Found, IReadOnlyList<Diagnostic> Diagnostics);

/// <summary>The result of a check: one entry per file, in the order given.</summary>
public sealed record CheckReport(IReadOnlyList<FileCheck> Files)
{
    /// <summary>Errors, counting a missing file as one.</summary>
    public int Errors => Files.Sum(f => f.Found ? f.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error) : 1);

    /// <summary>Warnings.</summary>
    public int Warnings => Files.Sum(f => f.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning));

    /// <summary>Notes of any other severity.</summary>
    public int Infos => Files.Sum(f => f.Diagnostics.Count(d => d.Severity is not (DiagnosticSeverity.Error or DiagnosticSeverity.Warning)));
}

/// <summary>
/// The core of <c>kmila check</c> (v3.3.2 E, engine queue M13), shared by the CLI and the MCP connector: every file is
/// analysed on its own, as GHDL analyses it (its lint, its parse error, a file with no unit), and then each root of the
/// files — a unit with a body that no unit of the files instantiates, and that instantiates something — is elaborated, so
/// what GHDL rejects when it elaborates (a unit or an architecture that is not there, an association it does not accept)
/// is reported too, at its file and line. Nothing is printed.
/// </summary>
public static class CheckService
{
    /// <summary>Checks <paramref name="files"/> (full paths).</summary>
    /// <param name="files">The files to check.</param>
    /// <param name="unitHints">The host's advice about units the files may name and not declare (<see cref="UnitHints"/>,
    /// M18); null: what the App knows about the board's units (<see cref="BoardUnitHints"/>).</param>
    /// <param name="board">The board, where the host has one (kmila-mcp): its blocks library goes with each elaboration as
    /// implicit sources (P26).</param>
    /// <exception cref="NotSupportedException">The files are of no supported language, or of several.</exception>
    public static CheckReport Check(IReadOnlyList<string> files, IReadOnlyDictionary<string, string>? unitHints = null,
        IBoardHost? board = null)
    {
        unitHints ??= BoardUnitHints.For(board);
        var existing = files.Where(File.Exists).ToList();
        var frontend = Frontends.ForSources(files);
        // The board's library counts as declared in the analysis as in the elaboration (P26, M19).
        var implicitSources = board?.ImplicitSources() ?? [];
        var analyzed = frontend.AnalyzeEach(existing, implicitSources);
        var unitByFile = analyzed.ToDictionary(a => a.File, a => a.Unit);
        var elaboration = ElaborationDiagnostics(frontend, existing, analyzed, implicitSources);

        var checks = new List<FileCheck>();
        foreach (var file in files)
        {
            if (!unitByFile.TryGetValue(file, out var unit))
            {
                checks.Add(new FileCheck(file, false, []));
                continue;
            }
            // Lint diagnostics are kept even when the parse failed.
            var diags = new List<Diagnostic>(unit.Diagnostics);
            if (unit.Error != null)
                diags.Add(Diagnostic.FromAnyException(unit.Error, unit.Source, "PARSE-ERROR"));
            else if (unit.Units.Count == 0)
                diags.Add(new Diagnostic { Severity = DiagnosticSeverity.Warning, Line = 1, Code = "NO-ENTITY", Message = "no entity was parsed from this file" });
            if (elaboration.TryGetValue(file, out var elaborated)) diags.AddRange(elaborated);
            UnitHints.Apply(diags, unitHints, frontend.Language.Names);
            checks.Add(new FileCheck(file, true, [.. diags.Select(d => d.AsValidated()).OrderBy(d => d.Line).ThenBy(d => d.StartColumn)]));
        }
        return new CheckReport(checks);
    }

    /// <summary>
    /// What elaborating each root of <paramref name="analyzed"/> reports, by the root's file: the load's failure (with its
    /// own file and line when it has them) and what the load did to the design (<see cref="DesignResult.IsElaborationNotice"/>). Files that do not
    /// parse are left out: their parse error is the one to fix first.
    /// </summary>
    private static Dictionary<string, List<Diagnostic>> ElaborationDiagnostics(
        IHdlFrontend frontend, IReadOnlyList<string> files, IReadOnlyList<(string File, ParsedUnit Unit)> analyzed,
        IReadOnlyList<ImplicitSource> implicitSources)
    {
        var found = new Dictionary<string, List<Diagnostic>>(StringComparer.Ordinal);
        if (analyzed.Any(a => a.Unit.Error is not null)) return found;
        var units = analyzed.SelectMany(a => a.Unit.Units.Select(u => (a.File, Unit: u))).ToList();
        // The tops by the front-end's one rule (Roots), in the files' order; one without instances has nothing to elaborate.
        foreach (var root in frontend.Roots(units.Select(u => u.Unit)).Where(r => r.Design.Instances.Count > 0))
        {
            string file = units.First(u => ReferenceEquals(u.Unit, root)).File;
            var design = frontend.LoadDesign(new DesignRequest { Files = files, Entry = root.Name, EntryIsExplicit = true, Elaborate = true, ImplicitSources = implicitSources });
            var diags = new List<Diagnostic>();
            if (design.Error is { } error)
                diags.Add(Diagnostic.FromAnyException(error, null, "ELAB-ERROR") is var d && d.File is null ? d with { File = file } : d);
            diags.AddRange(design.Diagnostics.Where(DesignResult.IsElaborationNotice));
            if (diags.Count == 0) continue;
            if (!found.TryGetValue(file, out var list)) found[file] = list = [];
            list.AddRange(diags);
        }
        return found;
    }
}
