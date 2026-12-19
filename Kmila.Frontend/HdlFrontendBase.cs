using System.Runtime.ExceptionServices;
using Interpreter.Engine;
using Interpreter.Vhdl.Analysis;

namespace Kmila.Frontend;

/// <summary>
/// Language-neutral design-loading workflow. A language only supplies how to
/// scan declarations, parse one text, and (optionally) elaborate a hierarchy;
/// a load of its own per call (<see cref="DesignLoad"/>), source discovery, target selection and top
/// picking are shared and enforced here.
/// </summary>
public abstract class HdlFrontendBase : IHdlFrontend
{
    public abstract HdlLanguage Language { get; }

    /// <summary>Registers in <paramref name="load"/> the declarations of <paramref name="files"/>; what it could not register goes to <paramref name="log"/>.</summary>
    protected abstract void ScanCore(DesignLoad load, IEnumerable<string> files, Action<string>? log);

    /// <summary>
    /// Registers in <paramref name="load"/> what a text read on its own needs (the language's predefined units and the
    /// declarations of the text itself), as <see cref="ScanCore"/> does for the files of a project.
    /// </summary>
    protected abstract void ScanTextCore(DesignLoad load, string source, Action<string>? log);

    /// <summary>
    /// Parses one text in <paramref name="load"/>; <paramref name="companions"/> are the project's other
    /// sources, from which design units the text needs but does not hold are taken
    /// (an architecture's entity, an entity's architecture).
    /// </summary>
    protected abstract ParsedUnit ParseCore(DesignLoad load, string source, IReadOnlyList<string> companions, CancellationToken cancellationToken);

    /// <summary>
    /// Lowers one parsed design unit (with its body) to the language-neutral IR the engine runs;
    /// <paramref name="lineMap"/> locates the lines of an elaborated text.
    /// </summary>
    protected abstract Interpreter.Ir.IrDesign Lower(Entity unit, Interpreter.Vhdl.Analysis.ElaborationLineMap? lineMap);

    /// <summary><see cref="ParseCore"/> with this front-end's <see cref="Lower"/> attached to the unit.</summary>
    private ParsedUnit Parse(DesignLoad load, string source, IReadOnlyList<string> companions, CancellationToken cancellationToken) =>
        ParseCore(load, source, companions, cancellationToken).LoweredBy(Lower);

    /// <summary>
    /// The flattened text of the hierarchy under <paramref name="entry"/> in <paramref name="files"/>, elaborated in
    /// <paramref name="load"/> (whose registries it reads and fills); null when the language has no elaborator or the
    /// top's own text can be parsed as is.
    /// </summary>
    protected virtual string? ElaborateCore(DesignLoad load, IReadOnlyList<string> files, string entry) => null;

    /// <summary>The entity <paramref name="entry"/> designates in <paramref name="files"/>, analysed in <paramref name="load"/>.</summary>
    protected virtual string? ResolveEntityNameCore(DesignLoad load, IReadOnlyList<string> files, string entry) => entry;

    /// <inheritdoc/>
    /// <remarks>A load of its own: the design units of <paramref name="files"/> are analysed for this call only.</remarks>
    public string? ElaborateSource(IReadOnlyList<string> files, string entry) => ElaborateCore(new DesignLoad(), files, entry);

    /// <inheritdoc/>
    public ParsedUnit? Flatten(DesignResult design, string top, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(design);
        return ElaborateCore(design.Load, design.Sources, top) is { } flat ? Parse(design.Load, flat, [], cancellationToken) : null;
    }

    /// <inheritdoc/>
    public virtual ParsedUnit? SpecializeUnit(DesignLoad load, string source, string unit, IReadOnlyDictionary<string, string> generics,
        CancellationToken cancellationToken = default) => null;

    /// <inheritdoc />
    /// <remarks>A load of its own: the design units of <paramref name="files"/> are analysed for this call only.</remarks>
    public string? ResolveEntityName(IReadOnlyList<string> files, string entry) => ResolveEntityNameCore(new DesignLoad(), files, entry);

    /// <inheritdoc />
    public abstract Interpreter.Ir.IrValue ParseValue(Interpreter.Ir.IrSignal signal, Interpreter.Ir.IrPath? part, string text);

    /// <inheritdoc />
    public abstract Interpreter.Ir.IrPortRef? ResolvePort(Interpreter.Ir.IrDesign design, string path);

    /// <inheritdoc />
    public virtual string? LoadCounters(Interpreter.Ir.IrDesign design) => null;

    /// <summary>The diagnostic for a top unit the design does not have (language wording).</summary>
    protected virtual string MissingTopMessage(string entry) => $"cannot find top unit \"{entry}\"";

    /// <summary>The diagnostic for a top unit declared without a body (language wording).</summary>
    protected virtual string TopWithoutBodyMessage(string name) => $"top unit \"{name}\" has no body";

    /// <inheritdoc />
    public virtual IReadOnlyList<string> DeclaredLibraryUnits(string source) => [];

    /// <inheritdoc />
    public virtual string? LibraryUnitText(string source, string name) => null;

    public virtual Task<PreparedLibraries?> PrepareLibrariesAsync(
        LibraryCompiler.Services.LibraryCompiler? compiler, IReadOnlyList<string> sources,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<PreparedLibraries?>(null);

    /// <inheritdoc />
    public virtual void SeedLibraries(DesignLoad load, PreparedLibraries libraries) { }

    /// <inheritdoc />
    public void ScanSources(DesignLoad load, IEnumerable<string> files, Action<string>? log = null)
        => ScanCore(load, files, log);

    /// <inheritdoc />
    /// <remarks>
    /// A load of its own (v3.2.7 C3): the language's predefined units and the text's own declarations are
    /// registered first; what could not be registered is a warning of the unit.
    /// </remarks>
    public ParsedUnit ParseSource(string source, CancellationToken cancellationToken = default)
    {
        var load = new DesignLoad();
        var scanLog = new List<string>();
        ScanTextCore(load, source, scanLog.Add);
        return WithScanWarnings(Parse(load, source, [], cancellationToken), scanLog, "this text");
    }

    /// <inheritdoc />
    public ParsedUnit ParseSource(DesignLoad load, string source, CancellationToken cancellationToken = default) =>
        Parse(load, source, [], cancellationToken);

    /// <inheritdoc />
    /// <remarks>A load of its own: the file is scanned as the one source of a project, then parsed.</remarks>
    public ParsedUnit ParseFile(string path, CancellationToken cancellationToken = default)
    {
        var load = new DesignLoad();
        var scanLog = new List<string>();
        ScanCore(load, [path], scanLog.Add);
        return WithScanWarnings(ParseFile(load, path, cancellationToken), scanLog, $"\"{Path.GetFileName(path)}\"");
    }

    /// <summary><paramref name="unit"/> with a <see cref="ScanIncomplete"/> warning per line of <paramref name="scanLog"/>.</summary>
    private static ParsedUnit WithScanWarnings(ParsedUnit unit, IEnumerable<string> scanLog, string subject)
    {
        unit.Diagnostics.AddRange(scanLog.Select(line => ScanIncomplete(subject, line)));
        return unit;
    }

    /// <summary>
    /// The warning for a declaration of <paramref name="subject"/> that the scan could not register before the parse;
    /// <paramref name="reason"/> is the scan's log line (which step, which file, the failure).
    /// </summary>
    internal static Parser.Models.Diagnostic ScanIncomplete(string subject, string reason) => new()
    {
        Severity = Parser.Models.DiagnosticSeverity.Warning,
        Code = "SCAN-INCOMPLETE",
        Message = $"a declaration of {subject} could not be registered before it was parsed ({reason}); a name it declares may read as undeclared",
        Line = 1,
    };

    /// <inheritdoc />
    public ParsedUnit ParseFile(DesignLoad load, string path, CancellationToken cancellationToken = default)
    {
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception ex) { return new ParsedUnit(load, string.Empty, [], [], ExceptionDispatchInfo.Capture(ex)).LoweredBy(Lower); }
        return ParseSource(load, text, cancellationToken);
    }

    public IReadOnlyList<string> DiscoverSources(string root, bool recursive = true)
    {
        if (!Directory.Exists(root)) return [];
        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        return SourceOrder.Sort(root, Directory.EnumerateFiles(root, "*.*", option)
                        .Where(f => Language.Owns(f) && !HdlLanguages.IsGeneratedArtifact(f)));
    }

    public DesignResult LoadDesign(DesignRequest request, CancellationToken cancellationToken = default)
    {
        var log = new List<string>();
        // Each load has its own registries (v3.2.7 C1), passed to everything that reads them (C3): its result carries them.
        var load = new DesignLoad(new DesignContext
        {
            TextioDirectory = request.TextioDirectory,
            Progress = request.Progress ?? new ProgressReporter(),
        });
        if (request.Libraries is { Count: > 0 } libraries) SeedLibraries(load, libraries);

        var sources = request.Files?.Where(f => Language.Owns(f) && File.Exists(f)).ToList()
                      ?? (request.Root != null ? DiscoverSources(request.Root, request.Recursive) : []);

        ScanCore(load, sources, log.Add);

        var target = request.ParseTarget
                     ?? sources.FirstOrDefault(f => !string.IsNullOrEmpty(request.Entry) &&
                            string.Equals(Path.GetFileNameWithoutExtension(f), request.Entry, IdentifierComparison))
                     ?? sources.FirstOrDefault();
        if (target == null)
            return new DesignResult(load, Language, sources, null, null, null, false, log,
                new InvalidOperationException($"No {Language.DisplayName} source ({string.Join("/", Language.Extensions)}) found."));

        string? text = null;
        bool elaborated = false;
        if (request.Elaborate && !string.IsNullOrEmpty(request.Entry))
        {
            try
            {
                text = ElaborateCore(load, sources, request.Entry!);
                if (text != null)
                {
                    elaborated = true;
                    log.Add($"[elab] inlined components for {request.Entry}");
                }
            }
            catch (Parser.Models.ParserException ex)
            {
                // An unresolvable unit or binding is the design's error, as in GHDL.
                return new DesignResult(load, Language, sources, target, null, null, false, log, ex);
            }
            catch (Exception ex)
            {
                log.Add($"[elab] elaboration failed, falling back to original source: {ex.Message}");
            }
        }

        var unit = Parse(load, text ?? File.ReadAllText(target), elaborated ? [] : sources, cancellationToken);
        string? topName = string.IsNullOrEmpty(request.Entry) ? null : ResolveEntityNameCore(load, sources, request.Entry!) ?? request.Entry;
        var top = PickTop(unit.Entities, topName);
        var entryError = CheckEntry(request, topName, top, unit, log);
        return new DesignResult(load, Language, sources, target, unit, top, elaborated, log, entryError);
    }

    /// <summary>
    /// G23: a top unit that the design does not have (or that has no
    /// architecture) is an error when the entry was named explicitly — GHDL:
    /// <c>cannot find entity or configuration</c> — and a warning when it was
    /// inferred, in which case the first entity with an architecture is used.
    /// </summary>
    private Exception? CheckEntry(DesignRequest request, string? topName, Entity? top, ParsedUnit unit, List<string> log)
    {
        if (topName == null || unit.Error != null || (top != null && top.Name.Equals(topName, IdentifierComparison)))
            return null;
        bool declared = unit.Entities.Any(e => e.Name.Equals(topName, IdentifierComparison));
        string message = declared ? TopWithoutBodyMessage(topName) : MissingTopMessage(request.Entry!);
        if (request.EntryIsExplicit) return new InvalidOperationException(message);
        string fallback = top == null ? "" : $"; using \"{top.Name}\"";
        log.Add($"[top] {message}{fallback}");
        unit.Diagnostics.Add(new Parser.Models.Diagnostic
        {
            Severity = Parser.Models.DiagnosticSeverity.Warning,
            Code = declared ? "ENTRY-NO-BODY" : "ENTRY-NOT-FOUND",
            Message = message + fallback,
            Line = 1,
        });
        return null;
    }

    public IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(
        IReadOnlyList<string> files, CancellationToken cancellationToken = default)
    {
        var load = new DesignLoad();   // the files are analysed together, in one load of their own
        var existing = files.Where(File.Exists).ToList();
        var scanLog = new List<string>();
        ScanCore(load, existing, scanLog.Add);
        // The scan is shared: a declaration it could not register may read as undeclared in any of the files.
        return existing.Select(f => (f, WithScanWarnings(Parse(load, File.ReadAllText(f), existing, cancellationToken), scanLog, "the files analysed together"))).ToList();
    }

    public DesignUnit? PickTop(IEnumerable<DesignUnit> units, string? entry)
    {
        var all = units.ToList();
        return PickTop(all.Select(u => u.Entity), entry) is { } top ? all.First(u => ReferenceEquals(u.Entity, top)) : null;
    }

    /// <inheritdoc />
    public Entity? PickTop(IEnumerable<Entity> entities, string? entry) =>
        (!string.IsNullOrEmpty(entry)
            ? entities.FirstOrDefault(e => string.Equals(e.Name, entry, IdentifierComparison) && e.Architecture != null)
            : null)
        ?? entities.FirstOrDefault(e => e.Architecture != null);

    /// <summary>How identifiers (entity names, entry points) compare in this language.</summary>
    protected StringComparison IdentifierComparison =>
        Language.CaseSensitiveIdentifiers ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
}
