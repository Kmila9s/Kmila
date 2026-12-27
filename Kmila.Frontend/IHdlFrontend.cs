using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Interpreter.Ir;
using Parser.Models;
using Interpreter.Vhdl.Analysis;

namespace Kmila.Frontend;

/// <summary>
/// Turns HDL source files into the engine's executable design model.
/// One implementation per <see cref="HdlLanguage"/>.
/// </summary>
public interface IHdlFrontend
{
    /// <summary>The language this front-end handles.</summary>
    HdlLanguage Language { get; }

    /// <summary>
    /// Full design load: reset engine state, scan every source, optionally
    /// elaborate the hierarchy, parse, and pick the top entity.
    /// Never throws for design errors — inspect <see cref="DesignResult.Error"/>.
    /// </summary>
    DesignResult LoadDesign(DesignRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Names of the library units (VHDL packages) declared in
    /// <paramref name="source"/>, in source order and without duplicates.
    /// Bodies are not declarations. Empty for languages without library units.
    /// </summary>
    IReadOnlyList<string> DeclaredLibraryUnits(string source);

    /// <summary>
    /// The text of library unit <paramref name="name"/> inside
    /// <paramref name="source"/> (declaration through its closing statement),
    /// or null when the unit is not found or its end cannot be located.
    /// </summary>
    string? LibraryUnitText(string source, string name);

    /// <summary>Lists this language's user sources under <paramref name="root"/>.</summary>
    IReadOnlyList<string> DiscoverSources(string root, bool recursive = true);

    /// <summary>
    /// Registers declarations from <paramref name="files"/> (entities,
    /// package subtypes, declared names) into the registries of <paramref name="load"/>
    /// so cross-file references resolve. Best-effort per file (<paramref name="log"/> says what was skipped).
    /// </summary>
    void ScanSources(DesignLoad load, IEnumerable<string> files, Action<string>? log = null);

    /// <summary>
    /// Parses one source text in a load of its own (v3.2.7 C3): the language's predefined units and the
    /// text's own declarations are registered first, as a project's load does for a file.
    /// </summary>
    ParsedUnit ParseSource(string source, CancellationToken cancellationToken = default);

    /// <summary>Parses one source text in <paramref name="load"/>, with what its scan registered.</summary>
    ParsedUnit ParseSource(DesignLoad load, string source, CancellationToken cancellationToken = default);

    /// <summary>Reads and parses one file in <paramref name="load"/>; an I/O failure is reported as the unit's error.</summary>
    ParsedUnit ParseFile(DesignLoad load, string path, CancellationToken cancellationToken = default);

    /// <summary>The entry unit when it has a body, else the first of <see cref="Roots"/>, else the first unit that has one
    /// (identifiers compared with this language's case rule).</summary>
    DesignUnit? PickTop(IEnumerable<DesignUnit> units, string? entry);

    /// <summary>
    /// The units of <paramref name="units"/> with a body that no other of them instantiates, in source order (the first of a
    /// name): the tops GHDL's <c>--find-top</c> looks for (v3.3.3 N6).
    /// </summary>
    IReadOnlyList<DesignUnit> Roots(IEnumerable<DesignUnit> units);

    /// <summary>VHDL view of <see cref="PickTop(IEnumerable{DesignUnit}, string?)"/>: kept for the UI until it moves to
    /// <see cref="DesignUnit"/> (UI queue P17; v3.3.0 B).</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    Interpreter.Vhdl.Analysis.Entity? PickTop(IEnumerable<Interpreter.Vhdl.Analysis.Entity> entities, string? entry);

    /// <summary>
    /// Unit <paramref name="unit"/> of <paramref name="source"/> analysed again with its generics
    /// fixed to <paramref name="generics"/> (name → value as written): what an instance with a
    /// generic map elaborates. Null when the unit declares no generics or this language cannot
    /// specialize a unit; a specialized text that does not analyse is the unit's error. Analysed in
    /// <paramref name="load"/> (the load of the unit being specialized: its packages).
    /// </summary>
    ParsedUnit? SpecializeUnit(DesignLoad load, string source, string unit, IReadOnlyDictionary<string, string> generics,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The value <paramref name="text"/> (a stimulus or an initial value from the UI, the API or the
    /// CLI, written in this language) for <paramref name="signal"/>, or for its <paramref name="part"/>
    /// (v3.2.5 D3: text becomes a value only in the front-end; the engine takes values).
    /// </summary>
    IrValue ParseValue(IrSignal signal, IrPath? part, string text);

    /// <summary>
    /// The port of <paramref name="design"/> that <paramref name="path"/> names, written in this language (a
    /// port name, optionally followed by index, slice or field selectors), and the part it selects; null when
    /// no port has that name or the selectors do not apply (v3.2.6 A: the syntax lives in the front-end).
    /// </summary>
    IrPortRef? ResolvePort(IrDesign design, string path);

    /// <summary>
    /// One line with the front-end's own counters for the load <paramref name="design"/> came from (parse hot-path
    /// counters, for the run's <c>[diag]</c> log), or null when the language has none or they are not enabled.
    /// </summary>
    string? LoadCounters(IrDesign design) => null;

    /// <summary>
    /// Flattens the hierarchy rooted at unit <paramref name="entry"/> of the design
    /// in <paramref name="files"/> (analysis order) into one source text, or null
    /// when the top's own file can be parsed as is (or the language has no elaborator). The design
    /// units are analysed in a load of their own, for this call only.
    /// </summary>
    /// <exception cref="Parser.Models.ParserException">A named unit or binding cannot be resolved.</exception>
    string? ElaborateSource(IReadOnlyList<string> files, string entry);

    /// <summary>
    /// The hierarchy under <paramref name="top"/> of the loaded <paramref name="design"/>, flattened into one text and
    /// parsed in the design's load (its packages, its libraries; v3.2.7 C3); null when the top's own text is already
    /// flat or the language has no elaborator.
    /// </summary>
    /// <exception cref="Parser.Models.ParserException">A named unit or binding cannot be resolved.</exception>
    ParsedUnit? Flatten(DesignResult design, string top, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether <paramref name="source"/> (one file's text) declares a unit named <paramref name="name"/> that can be a
    /// design's top (in VHDL an entity or a configuration), read from the text alone: no load, no analysis. A
    /// mixed-language design picks the front-end of its top this way and loads once (v3.3.1 A4, S5).
    /// </summary>
    bool DeclaresTop(string source, string name);

    /// <summary>
    /// Seeds the symbols of <paramref name="libraries"/> (compiled by <see cref="HdlLibraries.PrepareAsync"/>) into the
    /// registries of <paramref name="load"/>; a language without libraries ignores them.
    /// </summary>
    void SeedLibraries(DesignLoad load, PreparedLibraries libraries) { }

    /// <summary>
    /// Scans all <paramref name="files"/> into one load of their own so cross-file
    /// references resolve, then parses each file on its own in it (e.g. for linting).
    /// </summary>
    IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(
        IReadOnlyList<string> files, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see cref="AnalyzeEach(IReadOnlyList{string}, CancellationToken)"/> with the sources the host carries (M16, M19): those the
    /// files use and do not declare are analysed with them, so a <c>use</c> of one of their units is not «not found». Only
    /// <paramref name="files"/> are returned. A front-end without implicit sources analyses the files alone.
    /// </summary>
    IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(
        IReadOnlyList<string> files, IReadOnlyList<ImplicitSource> implicitSources, CancellationToken cancellationToken = default) =>
        AnalyzeEach(files, cancellationToken);
}

/// <summary>
/// A source a host carries (v3.3.3 N6, M16): <paramref name="FileName"/> (its language's extension), its
/// <paramref name="Text"/>, and where it comes from (<paramref name="Origin"/>, e.g. «kmila_hw integrada, KmilaHardware 0.9.0»),
/// which the file a load analyses it from is named with, so every message about it says so.
/// </summary>
public sealed record ImplicitSource(string FileName, string Text, string Origin);

/// <summary>What to load.</summary>
public sealed record DesignRequest
{
    /// <summary>Project directory. Sources are discovered here unless <see cref="Files"/> is given.</summary>
    public string? Root { get; init; }

    /// <summary>Explicit source list (overrides discovery). Order is significant.</summary>
    public IReadOnlyList<string>? Files { get; init; }

    /// <summary>Top unit (entity, or a configuration of one). Also selects the parse target by file stem.</summary>
    public string? Entry { get; init; }

    /// <summary>
    /// True when the caller named <see cref="Entry"/> explicitly (an <c>--entity</c>
    /// option, an API <c>entryPoint</c>): a unit that does not exist is then an
    /// error, as for GHDL. False when it was inferred (e.g. from the top file's
    /// name): the first entity with an architecture is used, with a warning.
    /// </summary>
    public bool EntryIsExplicit { get; init; } = true;

    /// <summary>Explicit file to parse; otherwise the file named after <see cref="Entry"/>, else the first source.</summary>
    public string? ParseTarget { get; init; }

    /// <summary>Inline component instances into one flat design (requires <see cref="Entry"/>).</summary>
    public bool Elaborate { get; init; }

    /// <summary>Recurse into sub-directories when discovering sources.</summary>
    public bool Recursive { get; init; } = true;

    /// <summary>
    /// The libraries the sources import, compiled by <see cref="HdlLibraries.PrepareAsync"/>: the load seeds
    /// their symbols into its registries before it scans (null: none).
    /// </summary>
    public PreparedLibraries? Libraries { get; init; }

    /// <summary>The folder the design's relative <c>std.textio</c> file names open from (its project); null: the current directory.</summary>
    public string? TextioDirectory { get; init; }

    /// <summary>
    /// Sources a host carries for its designs (the board's <c>kmila_hw</c>, M16): each is analysed in <c>work</c> before the
    /// project's files when a project file names one of its units and none declares any of them (the project's own wins).
    /// </summary>
    public IReadOnlyList<ImplicitSource> ImplicitSources { get; init; } = [];

    /// <summary>
    /// What the host advises when the design names a unit the load does not have (M18), by unit name: added to the message
    /// of a <c>use</c> clause or an instance that names it (<see cref="UnitHints"/>). E.g. the board's <c>kmila_hw</c> in a
    /// head without the board. Empty: the messages say only what GHDL and Kmila know.
    /// </summary>
    public IReadOnlyDictionary<string, string> UnitHints { get; init; } = new Dictionary<string, string>();

    /// <summary>Where the load reports its progress and is cancelled (the host's, subscribed to); null: nobody listens.</summary>
    public Interpreter.Engine.ProgressReporter? Progress { get; init; }
}

/// <summary>Result of parsing one source text.</summary>
public sealed class ParsedUnit
{
    internal ParsedUnit(DesignLoad load, string source, List<Entity> entities, List<Diagnostic> diagnostics, ExceptionDispatchInfo? error)
    {
        Source = source; Entities = entities; Diagnostics = diagnostics; _error = error;
        Load = load; // the load that parsed it
        // An elaborated text locates its errors in the files the user wrote (G82).
        LineMap = Interpreter.Vhdl.Analysis.ElaborationLineMap.Parse(source);
        if (LineMap is null) return;
        if (error?.SourceException is Parser.Models.ParserException parseError)
            _error = ExceptionDispatchInfo.Capture(LineMap.Relocate(parseError));
        else if (error?.SourceException is Parser.Repositories.TokenStream.StreamerException streamError)
            _error = ExceptionDispatchInfo.Capture(LineMap.Relocate(streamError));
        else if (error?.SourceException is Interpreter.Engine.Models.NestingTooDeepException deep)
            _error = ExceptionDispatchInfo.Capture(LineMap.Relocate(deep));
        for (int i = 0; i < diagnostics.Count; i++) diagnostics[i] = LineMap.Relocate(diagnostics[i]);
    }

    /// <summary>Where the lines of an elaborated text come from; null for a source as written.</summary>
    public Interpreter.Vhdl.Analysis.ElaborationLineMap? LineMap { get; }

    private readonly ExceptionDispatchInfo? _error;
    private Func<Entity, ElaborationLineMap?, IrDesign> _lower = null!;

    /// <summary>Sets how this unit's design units lower to the IR (the producing front-end's); returns the unit.</summary>
    internal ParsedUnit LoweredBy(Func<Entity, ElaborationLineMap?, IrDesign> lower)
    {
        _lower = lower;
        return this;
    }

    /// <summary>
    /// The language-neutral form of <paramref name="unit"/> (one of <see cref="Entities"/>; without an
    /// architecture, its interface): what the engine, the stimulus builder, the harness, synthesis
    /// and the flow diagrams read. Lowered once per unit (the front-end keeps the description).
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public IrDesign IrOf(Entity unit) => _lower(unit, LineMap);

    /// <summary>The load that parsed this unit (v3.2.7 C1): the registries its lowering and runs read.</summary>
    internal DesignLoad Load { get; }

    private List<DesignUnit>? _units;

    /// <summary>
    /// Every design unit the parse produced, in source order (v3.3.0 B): name, body, ports and IR (<see cref="DesignUnit.Design"/>),
    /// without the front-end's own types. Possibly partial when <see cref="Error"/> is set.
    /// </summary>
    public IReadOnlyList<DesignUnit> Units => _units ??= Entities.Where(e => e is not null).Select(e => new DesignUnit(this, e)).ToList();

    /// <summary>The text that was parsed.</summary>
    public string Source { get; }

    /// <summary>Every entity the parse produced (possibly partial when <see cref="Error"/> is set). VHDL view of
    /// <see cref="Units"/>, kept for the UI until it moves to <see cref="DesignUnit"/> (UI queue P17; v3.3.0 B).</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public List<Entity> Entities { get; }

    /// <summary>Lint and parse diagnostics; populated even when the parse failed. Mutable so hosts can append.</summary>
    public List<Diagnostic> Diagnostics { get; }

    /// <summary>The parse failure, or null on success.</summary>
    public Exception? Error => _error?.SourceException;

    /// <summary>Rethrows the original parse exception (stack and type preserved) when the parse failed.</summary>
    public void ThrowIfFailed() => _error?.Throw();
}

/// <summary>Result of a full design load.</summary>
public sealed class DesignResult
{
    internal DesignResult(DesignLoad load, HdlLanguage language, IReadOnlyList<string> sources, string? sourcePath,
                          ParsedUnit? unit, DesignUnit? top, bool elaborated, List<string> log, Exception? setupError)
    {
        Load = load; Language = language; Sources = sources; SourcePath = sourcePath; Unit = unit;
        TopUnit = top; Elaborated = elaborated; Log = log; _setupError = setupError;
        Diagnostics = unit?.Diagnostics ?? [];
    }

    private readonly Exception? _setupError;

    /// <summary>
    /// What the load itself did to the design, to show with every run and check (v3.3.2 E, D): an elaboration Kmila could
    /// not do (<c>ELAB-FALLBACK</c>), an instance it left without inlining (<c>ELAB-INSTANCE-LEFT</c>) and an instance whose
    /// unit was not loaded (<c>GHDL-UNBOUND</c>, GHDL's <c>-Wbinding</c>), and a hierarchy that never ends (<c>ELAB-DEPTH</c>,
    /// v3.3.3 N6): in each, something of the design does not run.
    /// </summary>
    public static bool IsElaborationNotice(Parser.Models.Diagnostic diagnostic) =>
        diagnostic.Code is "ELAB-FALLBACK" or "ELAB-INSTANCE-LEFT" or "GHDL-UNBOUND" or "ELAB-DEPTH";

    public HdlLanguage Language { get; }

    /// <summary>The load (v3.2.7 C1): what it scanned, elaborated and parsed in (its unit's too).</summary>
    internal DesignLoad Load { get; }

    /// <summary>The VHDL registries of <see cref="Load"/>.</summary>
    internal Interpreter.Vhdl.Analysis.DesignContext Context => Load.Context;

    /// <summary>
    /// The load's default-value policy for the numeric vectors (engine queue M12): true when any source of the load uses
    /// <c>ieee.numeric_bit</c>, so its <c>signed</c>/<c>unsigned</c> are arrays of <c>bit</c> and start at <c>'0'</c>. It is the
    /// value the engine itself starts objects with; pass it to <c>FieldCodec.Template</c> for a record field's initial value.
    /// </summary>
    public bool NumericIsBit => Context.Packages.NumericIsBit;

    /// <summary>Every user source that was scanned.</summary>
    public IReadOnlyList<string> Sources { get; }

    /// <summary>The file chosen as parse target (before elaboration).</summary>
    public string? SourcePath { get; }

    /// <summary>The parsed unit (flattened source when <see cref="Elaborated"/>).</summary>
    public ParsedUnit? Unit { get; }

    /// <summary>All parsed entities: VHDL view of <see cref="Units"/>, kept for the UI (UI queue P17; v3.3.0 B).</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public IReadOnlyList<Entity> Entities => Unit?.Entities ?? [];

    /// <summary>The top entity: VHDL view of <see cref="TopUnit"/>, kept for the UI (UI queue P17; v3.3.0 B).</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Entity? Top => TopUnit?.Entity;

    /// <summary>Every design unit of the parsed unit (<see cref="ParsedUnit.Units"/>), in source order.</summary>
    public IReadOnlyList<DesignUnit> Units => Unit?.Units ?? [];

    /// <summary>The top unit: <see cref="DesignRequest.Entry"/> with a body, else the first with one; null when there is none.</summary>
    public DesignUnit? TopUnit { get; }

    /// <summary>The language-neutral form of <see cref="Top"/>, or null when there is no top.</summary>
    public IrDesign? Ir => TopUnit?.Design;

    /// <summary>True when the parsed text is the elaborated (flattened) design.</summary>
    public bool Elaborated { get; }

    /// <summary>Scan/elaboration notes (<c>[scan]</c>, <c>[subscan]</c>, <c>[elab]</c>).</summary>
    public List<string> Log { get; }

    /// <summary>The lines of <see cref="Log"/> the scan of the sources wrote: what it could not register (v3.3.0 C).</summary>
    internal IReadOnlyList<string> ScanLog { get; init; } = [];

    /// <summary>Diagnostics of the parsed unit. Mutable so hosts can append build errors.</summary>
    public List<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// What a check of this design rejects, as <c>kmila check</c> and GHDL do (rule 26): its errors, and the forms GHDL
    /// rejects that a run only warns about (<see cref="Diagnostic.AsValidated"/>). Empty when the check passes; a run
    /// still executes the design (execution is permissive). PENDIENTES_MOTOR M6: «Revisar sintaxis» fails with these.
    /// </summary>
    public IReadOnlyList<Diagnostic> CheckErrors =>
        Diagnostics.Select(d => d.AsValidated()).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    /// <summary>The text that was parsed (elaborated text when <see cref="Elaborated"/>).</summary>
    public string SourceText => Unit?.Source ?? string.Empty;

    /// <summary>The first failure: no source found, or the parse exception.</summary>
    public Exception? Error => _setupError ?? Unit?.Error;

    /// <summary>Rethrows <see cref="Error"/> unchanged.</summary>
    public void ThrowIfFailed()
    {
        if (_setupError != null) ExceptionDispatchInfo.Throw(_setupError);
        Unit?.ThrowIfFailed();
    }
}
