using Kmila.Frontend;
using Kmila.Shared.Services.Api;

namespace Kmila.CLI.Simulation;

/// <summary>
/// Loads a design to the point where its <see cref="DesignUnit"/>s are
/// available, without running it. Used by the analysis commands
/// (<c>synth</c>, <c>flow</c>, <c>fit</c>). Stages the sources in a throw-away
/// sandbox, delegates scan → elaborate → parse to the HDL front-end, and
/// captures the engine's Console chatter so command stdout stays clean. The
/// sandbox lives as long as the <see cref="Loaded"/> (dispose it): the load's
/// other sources are read from it after the call (<c>fit</c>'s hierarchy, v3.3.1 A2).
/// </summary>
public static class DesignLoader
{
    /// <summary>The parsed entities plus the one chosen as the top; disposing it deletes the sandbox.</summary>
    public sealed class Loaded : IDisposable
    {
        private readonly Action _release;

        internal Loaded(Action release) => _release = release;

        /// <summary>The load itself (its sources are the sandbox copies, alive until <see cref="Dispose"/>).</summary>
        public required DesignResult Result { get; init; }
        /// <summary>The unit selected as the top (matches <c>entry</c> when given, else the first with a body).</summary>
        public required Kmila.Frontend.DesignUnit Top { get; init; }
        /// <summary>Every parsed unit described in the IR, in source order (v3.2.4 F).</summary>
        public required IReadOnlyList<Interpreter.Ir.IrDesign> Designs { get; init; }
        /// <summary>Captured engine Console output during parse/elaborate.</summary>
        public string Console { get; init; } = string.Empty;

        /// <summary>Deletes the sandbox the sources were staged in.</summary>
        public void Dispose() => _release();
    }

    /// <summary>
    /// Stages the design, loads it through the front-end and returns the
    /// entities (dispose the result). Throws on a parse failure or when no
    /// entity with an architecture is found; the sandbox is then deleted.
    /// </summary>
    /// <param name="topFile">Primary source file (absolute path).</param>
    /// <param name="extraFiles">Additional sources.</param>
    /// <param name="entry">Preferred top entity name (defaults to the top file stem).</param>
    /// <param name="elaborate">Inline component instances. The schematic view passes
    /// false so the top's own architecture is synthesised with instances kept as
    /// black boxes — matching what the GUI schematic shows.</param>
    /// <param name="board">The board, where the host has one (kmila-mcp with KmilaHardware): its blocks library goes with
    /// the load as implicit sources (P26). The CLI has none: a design that uses it carries the files.</param>
    public static Loaded Load(string topFile, IReadOnlyList<string> extraFiles, string? entry,
        bool elaborate = true, Kmila.Shared.Services.Board.IBoardHost? board = null)
    {
        if (!File.Exists(topFile))
            throw new FileNotFoundException($"top file not found: {topFile}");

        var store = new SandboxProjectStore();
        var project = store.Create("cli-load", retain: false);
        var originalOut = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(captured);
        bool kept = false;
        try
        {
            var staged = SourceStaging.Stage(project, topFile, extraFiles, entry);

            var design = Frontends.ForPath(topFile).LoadDesign(new DesignRequest
            {
                Root = project.Path,
                Files = staged.Files.Select(n => Path.Combine(project.Path, n)).ToList(),
                Entry = staged.Entry,
                EntryIsExplicit = staged.EntryIsExplicit,
                Elaborate = elaborate,
                ImplicitSources = board?.ImplicitSources() ?? [],
                UnitHints = Kmila.Shared.Services.Board.BoardUnitHints.For(board),
            });
            design.ThrowIfFailed();
            if (design.Units.Count == 0)
                throw new InvalidOperationException("parser produced no entities (check the source syntax).");
            var top = design.TopUnit
                ?? throw new InvalidOperationException("no entity with an architecture found.");

            var loaded = new Loaded(() => store.Delete(project.Id))
            {
                Result = design,
                Top = top,
                Designs = [.. design.Units.Select(u => u.Design)],
                Console = captured.ToString(),
            };
            kept = true;
            return loaded;
        }
        finally
        {
            Console.SetOut(originalOut);
            if (!kept) store.Delete(project.Id);
        }
    }
}
