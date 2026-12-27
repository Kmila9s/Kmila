using Kmila.CLI.Cli;

namespace Kmila.CLI.Commands;

/// <summary>
/// Implements <c>kmila check</c> — parse + lint HDL files and report
/// diagnostics without running a simulation. A fast "does it compile?" gate for
/// CI and editors. Reuses the front-end's per-file diagnostics (lint pass +
/// parse errors).
/// </summary>
public static class CheckCommand
{
    /// <summary>Parses the file(s), prints diagnostics, and returns an exit code.</summary>
    /// <returns>0 when there are no errors, 1 when any error is found, 64 on a usage error.</returns>
    public static Task<int> RunAsync(string[] args)
    {
        var p = new ArgParser(args, "quiet", "q", "help", "h", "warnings-as-errors");
        if (p.Has("help", "h"))
        {
            Console.WriteLine(HelpText.Check());
            return Task.FromResult(0);
        }

        // Accept the file as --top-file/-t or as a bare positional, plus extra --file.
        var files = new List<string>();
        var top = p.Get("top-file", "main-file", "t");
        if (!string.IsNullOrWhiteSpace(top)) files.Add(top);
        files.AddRange(p.GetAll("file"));
        files.AddRange(p.Positionals);
        files = files.Select(Path.GetFullPath).Distinct().ToList();

        if (files.Count == 0)
        {
            Console.Error.WriteLine("kmila check: give a VHDL file (positional or --top-file). Try `kmila check --help`.");
            return Task.FromResult(64);
        }

        bool quiet = p.Has("quiet", "q");
        bool warnAsError = p.Has("warnings-as-errors");

        // The analysis and the elaboration of the roots (Services.CheckService, shared with the MCP connector). Synthesis
        // writes chatter to Console.Out; capture it so the diagnostics on stderr stay clean.
        Services.CheckReport report;
        var originalOut = Console.Out;
        Console.SetOut(new StringWriter());
        try { report = Services.CheckService.Check(files, Kmila.Shared.Services.Board.BoardUnitHints.For(board: null)); } // the CLI has no board (M18)
        catch (NotSupportedException ex)
        {
            Console.Error.WriteLine($"kmila check: {ex.Message}");
            return Task.FromResult(1);
        }
        finally { Console.SetOut(originalOut); }

        foreach (var file in report.Files)
        {
            if (!file.Found)
            {
                Console.Error.WriteLine($"kmila check: file not found: {file.File}");
                continue;
            }
            // The strict validator (rule 26): a form GHDL rejects is an error here, a warning when simulating.
            var name = Path.GetFileName(file.File);
            if (!quiet) foreach (var d in file.Diagnostics) Console.Error.WriteLine(d.Format(name));
        }
        int errors = report.Errors, warnings = report.Warnings, infos = report.Infos;

        if (!quiet)
            Console.Error.WriteLine($"[check] {errors} error(s), {warnings} warning(s), {infos} info across {files.Count} file(s)");

        bool failed = errors > 0 || (warnAsError && warnings > 0);
        return Task.FromResult(failed ? 1 : 0);
    }
}
