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

    /// <summary>How many notices <paramref name="load"/> holds: the mark <see cref="NoticesSince"/> reads from. None by default.</summary>
    protected virtual int NoticeMark(DesignLoad load) => 0;

    /// <summary>
    /// The notices <paramref name="load"/> gained after <paramref name="mark"/> (what elaboration found: a hierarchy that never
    /// ends, v3.3.3 N6), as diagnostics at the file and line they name. None by default.
    /// </summary>
    protected virtual IEnumerable<Parser.Models.Diagnostic> NoticesSince(DesignLoad load, int mark) => [];

    /// <summary>The entity <paramref name="entry"/> designates in <paramref name="files"/>, analysed in <paramref name="load"/>.</summary>
    protected virtual string? ResolveEntityNameCore(DesignLoad load, IReadOnlyList<string> files, string entry) => entry;

    /// <summary>
    /// The instances <paramref name="top"/>'s body still has after the load was elaborated (label, unit without its library,
    /// line of the parsed text): what elaboration did not inline, so nothing of it runs (v3.3.2 D, H5; from the IR since v3.3.3 N6).
    /// </summary>
    private static IEnumerable<(string Label, string Unit, int Line)> InstancesNotElaborated(DesignUnit top) =>
        top.Design.Instances.Select(i => (i.Label, i.Unit, i.SourceLine));

    /// <inheritdoc/>
    /// <remarks>
    /// A load of its own, scanned first as <see cref="LoadDesign"/> scans (v3.3.1 A4): a unit that uses a generic package
    /// of a later file finds it collected. The scan's warnings come with the design's own load, not here.
    /// </remarks>
    public string? ElaborateSource(IReadOnlyList<string> files, string entry)
    {
        var load = new DesignLoad();
        ScanCore(load, files, log: null);
        return ElaborateCore(load, files, entry);
    }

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
    public abstract bool DeclaresTop(string source, string name);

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
                        .Where(Language.ReadsSource));
    }

    public DesignResult LoadDesign(DesignRequest request, CancellationToken cancellationToken = default)
    {
        var log = new List<string>();
        // Each load has its own registries (v3.2.7 C1), passed to everything that reads them (C3): its result carries them.
        var load = new DesignLoad(new DesignContext
        {
            TextioDirectory = request.TextioDirectory,
            Cancellation = cancellationToken,
            Progress = request.Progress ?? new ProgressReporter(),
        });
        try { return LoadDesign(request, load, log, cancellationToken); }
        catch (OperationCanceledException ex) when (ex is not LoadCanceledException && cancellationToken.IsCancellationRequested)
        {
            // The caller's limit: which stage it stopped (a host reports how far the load got).
            throw new LoadCanceledException(load.Stage, ex);
        }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException ex)
        {
            // A text one of the scans cannot read in time (a crafted line, RegexLimits): the design's error, said so
            // (rule 25), never a load that hangs past its host's cut nor an ELAB-FALLBACK "Kmila failure".
            return new DesignResult(load, Language, request.Files ?? [], null, null, null, false, log,
                new Parser.Models.ParserException(Parser.Models.RegexLimits.Describe(ex), ex));
        }
    }

    /// <summary>What a best-effort catch of the load lets through: a stop or a text no scan can read in time.</summary>
    private static bool StopsTheLoad(Exception ex) =>
        ex is OperationCanceledException or System.Text.RegularExpressions.RegexMatchTimeoutException;

    /// <summary>
    /// <paramref name="unit"/>, unless the caller's token stopped its parse: a parse keeps that cancellation as its error, and a
    /// stopped load is a stop (<see cref="LoadCanceledException"/>), not a design error the run would report later.
    /// </summary>
    private static ParsedUnit ThrowIfStopped(ParsedUnit unit, CancellationToken cancellationToken)
    {
        if (unit.Error is OperationCanceledException && cancellationToken.IsCancellationRequested) unit.ThrowIfFailed();
        return unit;
    }

    private DesignResult LoadDesign(DesignRequest request, DesignLoad load, List<string> log, CancellationToken cancellationToken)
    {
        load.Stage = LoadStage.Scan;
        if (request.Libraries is { Count: > 0 } libraries) SeedLibraries(load, libraries);

        var project = request.Files?.Where(f => Language.Owns(f) && File.Exists(f)).ToList()
                      ?? (request.Root != null ? DiscoverSources(request.Root, request.Recursive) : []);
        List<string> sources;
        try { sources = SourcesOf(load, project, request.ImplicitSources, log, log); }
        catch (IOException ex) { return new DesignResult(load, Language, project, null, null, null, false, log, ex); }

        var scanLog = new List<string>();
        ScanCore(load, sources, line => { log.Add(line); scanLog.Add(line); });

        var target = request.ParseTarget
                     ?? project.FirstOrDefault(f => !string.IsNullOrEmpty(request.Entry) &&
                            string.Equals(Path.GetFileNameWithoutExtension(f), request.Entry, IdentifierComparison))
                     ?? project.FirstOrDefault();
        if (target == null)
            return new DesignResult(load, Language, sources, null, null, null, false, log,
                new InvalidOperationException($"No {Language.DisplayName} source ({string.Join("/", Language.Extensions)}) found."));

        string? text = null;
        bool elaborated = false;
        Exception? elaborationFailure = null;
        var elaborationNotices = new List<Parser.Models.Diagnostic>();
        if (request.Elaborate && !string.IsNullOrEmpty(request.Entry))
        {
            load.Stage = LoadStage.Elaborate;
            try { (text, elaborated) = Elaborate(load, sources, request.Entry!, log, elaborationNotices); }
            catch (Parser.Models.ParserException ex)
            {
                // An unresolvable unit or binding is the design's error, as in GHDL.
                return new DesignResult(load, Language, sources, target, null, null, false, log, ex);
            }
            catch (Exception ex) when (!StopsTheLoad(ex))
            {
                // Kmila's own failure: the run goes on with the source as written (rule 26), and says so (rule 25, v3.3.2 E).
                elaborationFailure = ex;
            }
        }

        load.Stage = LoadStage.Parse;
        var unit = ThrowIfStopped(Parse(load, text ?? File.ReadAllText(target), elaborated ? [] : sources, cancellationToken), cancellationToken);
        var written = unit.Units;   // the units as written, before an inferred top replaces the parse with its hierarchy
        // An entry inferred from the file name that names no unit (v3.3.2 E): elaborate the top the parse picks, instead of
        // running it without its instances in silence. CheckEntry then warns which top was used.
        if (request.Elaborate && !elaborated && elaborationFailure is null && !request.EntryIsExplicit && !string.IsNullOrEmpty(request.Entry)
            && unit.Error is null && ResolveEntityNameCore(load, sources, request.Entry!) is null && PickTop(unit.Units, null) is { } inferred)
        {
            try
            {
                load.Stage = LoadStage.Elaborate;
                (text, elaborated) = Elaborate(load, sources, inferred.Name, log, elaborationNotices);
                load.Stage = LoadStage.Parse;
                if (elaborated) unit = ThrowIfStopped(Parse(load, text!, [], cancellationToken), cancellationToken);
            }
            catch (Parser.Models.ParserException ex) { return new DesignResult(load, Language, sources, target, null, null, false, log, ex); }
            catch (Exception ex) when (!StopsTheLoad(ex)) { elaborationFailure = ex; }
        }
        unit.Diagnostics.AddRange(elaborationNotices);
        if (elaborationFailure is { } failure)
        {
            log.Add($"[elab] elaboration failed, falling back to original source: {failure.Message}");
            unit.Diagnostics.Add(new Parser.Models.Diagnostic
            {
                Severity = Parser.Models.DiagnosticSeverity.Warning,
                Code = "ELAB-FALLBACK",
                Line = 1,
                PositionKnown = false,
                File = target,
                Message = $"Kmila could not elaborate \"{request.Entry}\" ({failure.GetType().Name}: {failure.Message}); it runs " +
                          $"{Path.GetFileName(target)} as written, without inlining its instances, so what they drive stays at its initial value. " +
                          "This is a Kmila failure, not an error of the design: please report it with the design",
            });
        }
        string? topName = string.IsNullOrEmpty(request.Entry) ? null : ResolveEntityNameCore(load, sources, request.Entry!) ?? request.Entry;
        var top = PickTop(unit.Units, topName);
        var entryError = CheckEntry(request, topName, top, unit, written, log);
        // ELAB-FALLBACK already says the whole hierarchy runs without its instances.
        // A hierarchy cut where it never ends (ELAB-DEPTH) already says its instances stay unresolved.
        if (request.Elaborate && elaborationFailure is null && top is not null && unit.Error is null)
            ReportInstancesNotElaborated(load, sources, top, unit, log, cut: elaborationNotices.Any(n => n.Code == "ELAB-DEPTH"));
        UnitHints.Apply(unit.Diagnostics, request.UnitHints, Language.Names);
        return new DesignResult(load, Language, sources, target, unit, top, elaborated, log, entryError) { ScanLog = scanLog };
    }

    /// <summary>
    /// Rule 25 (v3.3.2 D, H5): an instance of the top that elaboration left as written does not run (the engine only runs
    /// what was inlined); a warning at its line says so, instead of a run that drops it in silence. A unit the load does
    /// not have is the design's (GHDL: «not bound», a warning too); one it has is Kmila's failure.
    /// </summary>
    private void ReportInstancesNotElaborated(DesignLoad load, IReadOnlyList<string> sources, DesignUnit top, ParsedUnit unit, List<string> log,
        bool cut)
    {
        // The sources by full path (two files of the same name in different folders are two files), each read at most once.
        var byFullPath = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in sources) byFullPath.TryAdd(Path.GetFullPath(source), source);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (label, unitName, line) in InstancesNotElaborated(top))
        {
            bool bound = ResolveEntityNameCore(load, sources, unitName) is not null;
            if (bound && cut) continue;
            string message = bound
                ? $"the instance \"{label}\" of \"{unitName}\" was not elaborated: Kmila did not inline it, so its processes do not run " +
                  "and what it drives keeps its initial value. This is a Kmila failure, not an error of the design: please report it with the design"
                : $"instance \"{label}\" of component \"{unitName}\" is not bound: no unit \"{unitName}\" was loaded, so nothing of it runs " +
                  "and what it drives keeps its initial value (GHDL warns the same, -Wbinding); add the file that declares it";
            log.Add($"[elab] {message}");
            var diagnostic = new Parser.Models.Diagnostic
            {
                Severity = Parser.Models.DiagnosticSeverity.Warning,
                Code = bound ? "ELAB-INSTANCE-LEFT" : "GHDL-UNBOUND",
                Line = line,
                Message = message,
                Subject = bound ? null : unitName,   // a host may know what to do about a unit it carries (UnitHints, M18)
            };
            // At the file and line the user wrote, the column on the instance's label.
            var placed = unit.LineMap?.Relocate(diagnostic) ?? diagnostic;
            string? path = placed.File is { } written && byFullPath.TryGetValue(Path.GetFullPath(written), out var found) ? found : null;
            unit.Diagnostics.Add(path is null ? placed : placed.OnText(label, texts.TryGetValue(path, out var text) ? text : texts[path] = File.ReadAllText(path)));
        }
    }

    /// <summary>
    /// The sources of a load: the implicit files <paramref name="project"/> needs (<see cref="ImplicitFiles"/>), then the
    /// project. Sets <see cref="DesignLoad.DeclaredUnits"/> to the units they declare, what a <c>use work.x</c> may name (M18).
    /// </summary>
    /// <exception cref="IOException">An implicit source could not be written; <see cref="DesignLoad.DeclaredUnits"/> keeps the project's units.</exception>
    private List<string> SourcesOf(DesignLoad load, IReadOnlyList<string> project, IReadOnlyList<ImplicitSource> implicitSources,
        List<string> unitsLog, List<string> implicitLog)
    {
        var declared = UnitsDeclaredBy(project, unitsLog);
        load.DeclaredUnits = declared;   // ImplicitFiles adds the units of the implicit sources it writes, once all are written
        return [.. ImplicitFiles(project, declared, implicitSources, implicitLog), .. project];
    }

    /// <summary>
    /// The names of the design units <paramref name="files"/> declare (<see cref="UnitNames"/>), compared as the language
    /// compares identifiers: what a <c>use work.x</c> may name (M18) and what keeps an implicit source out (M16). A file that
    /// cannot be read is left out and logged; the scan reports it too.
    /// </summary>
    private HashSet<string> UnitsDeclaredBy(IEnumerable<string> files, List<string> log)
    {
        var declared = new HashSet<string>(Language.Names.Comparer);
        foreach (var file in files)
        {
            try { declared.UnionWith(UnitNames(File.ReadAllText(file))); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.Add($"[units] {Path.GetFileName(file)}: {ex.Message}; a `use` clause cannot name its units");
            }
        }
        return declared;
    }

    /// <summary>
    /// The files <paramref name="implicitSources"/> of this language are analysed from (M16): one whose units a project file
    /// names and none of <paramref name="declared"/> (the project's units) is, written once to a folder of its own named by its
    /// content. A project that declares one of its units keeps its own (it copied the files, or declares the components
    /// itself). The units of each one analysed are added to <paramref name="declared"/>, so the project's clauses may name them.
    /// </summary>
    /// <exception cref="IOException">The file could not be written: the message names the source, its origin and the folder.</exception>
    private List<string> ImplicitFiles(IReadOnlyList<string> project, HashSet<string> declared, IReadOnlyList<ImplicitSource> implicitSources,
        List<string> log)
    {
        var own = implicitSources.Where(s => Language.Owns(s.FileName)).ToList();
        if (own.Count == 0) return [];
        var named = new HashSet<string>(Language.Names.Comparer);
        foreach (var file in project) named.UnionWith(Words(File.ReadAllText(file)));
        var files = new List<string>();
        var analysed = new List<string>();   // added after the loop: one source's units never keep another out
        foreach (var source in own)
        {
            var units = UnitNames(source.Text);
            if (units.FirstOrDefault(declared.Contains) is { } mine)
            {
                log.Add($"[implicit] the project declares \"{mine}\": its own is used, not the one of {source.Origin}");
                continue;
            }
            if (!units.Any(named.Contains)) continue;
            files.Add(ImplicitSourceFile.Write(source));
            analysed.AddRange(units);
            log.Add($"[implicit] {source.FileName} of {source.Origin}: analysed in work");
        }
        declared.UnionWith(analysed);
        return files;
    }

    /// <summary>The names of the design units <paramref name="text"/> declares (M16). None by default.</summary>
    protected virtual IReadOnlyList<string> UnitNames(string text) => [];

    /// <summary>The identifiers <paramref name="text"/> writes outside its comments (M16). None by default.</summary>
    protected virtual IEnumerable<string> Words(string text) => [];

    /// <summary>
    /// The flattened text of <paramref name="entry"/>'s hierarchy, and whether there was one to inline; what elaboration
    /// noticed goes to <paramref name="notices"/> (taken before the parse adds its own to the load).
    /// </summary>
    private (string? Text, bool Elaborated) Elaborate(DesignLoad load, IReadOnlyList<string> sources, string entry, List<string> log,
        List<Parser.Models.Diagnostic> notices)
    {
        int mark = NoticeMark(load);
        string? text;
        try { text = ElaborateCore(load, sources, entry); }
        finally { notices.AddRange(NoticesSince(load, mark)); }
        if (text != null) log.Add($"[elab] inlined components for {entry}");
        return (text, text != null);
    }

    /// <summary>
    /// G23: a top unit that the design does not have (or that has no
    /// architecture) is an error when the entry was named explicitly — GHDL:
    /// <c>cannot find entity or configuration</c> — and a warning when it was
    /// inferred, in which case the first entity with an architecture is used.
    /// </summary>
    private Exception? CheckEntry(DesignRequest request, string? topName, DesignUnit? top, ParsedUnit unit, IReadOnlyList<DesignUnit> written,
        List<string> log)
    {
        if (topName == null || unit.Error != null || (top != null && top.Name.Equals(topName, IdentifierComparison)))
            return null;
        bool declared = unit.Units.Any(u => u.Name.Equals(topName, IdentifierComparison));
        string message = declared ? TopWithoutBodyMessage(topName) : MissingTopMessage(request.Entry!);
        if (request.EntryIsExplicit) return new InvalidOperationException(message);
        var roots = Roots(written);
        string fallback = top == null ? ""
            : roots.Count > 1
                ? $"; using \"{top.Name}\", the first of the {roots.Count} units no other instantiates ({string.Join(", ", roots.Select(r => r.Name))}), " +
                  "where GHDL finds no top (ghdl --find-top): name the one to run"
                : $"; using \"{top.Name}\"";
        log.Add($"[top] {message}{fallback}");
        unit.Diagnostics.Add(new Parser.Models.Diagnostic
        {
            Severity = Parser.Models.DiagnosticSeverity.Warning,
            Code = declared ? "ENTRY-NO-BODY" : "ENTRY-NOT-FOUND",
            Message = message + fallback,
            Line = 1,
            PositionKnown = false,   // about the load, not a place in the file
        });
        return null;
    }

    public IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(
        IReadOnlyList<string> files, CancellationToken cancellationToken = default) => AnalyzeEach(files, [], cancellationToken);

    /// <inheritdoc />
    public IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(
        IReadOnlyList<string> files, IReadOnlyList<ImplicitSource> implicitSources, CancellationToken cancellationToken = default)
    {
        var load = new DesignLoad();   // the files are analysed together, in one load of their own
        var existing = files.Where(File.Exists).ToList();
        var scanLog = new List<string>();
        List<string> sources;
        // Which implicit source is analysed is information, not a scan failure: each scanLog line becomes a SCAN-INCOMPLETE
        // warning, so that log is not kept.
        try { sources = SourcesOf(load, existing, implicitSources, scanLog, implicitLog: []); }
        catch (IOException ex)
        {
            // The files are still analysed; a use of the implicit units then reads as «not found», and this says why.
            scanLog.Add($"[implicit] the sources the host carries could not be prepared ({ex.Message}); the files are analysed without them");
            sources = existing;
        }
        ScanCore(load, sources, scanLog.Add);
        // The scan is shared: a declaration it could not register may read as undeclared in any of the files.
        return existing.Select(f => (f, WithScanWarnings(Parse(load, File.ReadAllText(f), sources, cancellationToken), scanLog, "the files analysed together"))).ToList();
    }

    /// <inheritdoc />
    public DesignUnit? PickTop(IEnumerable<DesignUnit> units, string? entry) =>
        PickTop(units, u => u.Name, u => u.HasBody, Instantiates, entry);

    /// <inheritdoc />
    public Entity? PickTop(IEnumerable<Entity> entities, string? entry) =>
        PickTop(entities, e => e.Name, e => e.Architecture != null, Instantiates, entry);

    /// <inheritdoc />
    public IReadOnlyList<DesignUnit> Roots(IEnumerable<DesignUnit> units) => Roots(units.ToList(), u => u.Name, u => u.HasBody, Instantiates);

    // The units a body instantiates, by name: from the IR (read only when the entry does not settle the top).
    private static IEnumerable<string> Instantiates(DesignUnit unit) => unit.Design.Instances.Select(i => i.Unit);

    private static IEnumerable<string> Instantiates(Entity entity) =>
        entity.Architecture?.Instances.Select(i => i.EntityName[(i.EntityName.LastIndexOf('.') + 1)..]) ?? [];

    /// <summary>
    /// The one top rule: <paramref name="entry"/> when it has a body, else the first unit no other instantiates (as GHDL's
    /// <c>--find-top</c>; before v3.3.3 N6 a leaf written before its top was taken), else the first unit that has a body.
    /// </summary>
    private T? PickTop<T>(IEnumerable<T> units, Func<T, string> name, Func<T, bool> hasBody, Func<T, IEnumerable<string>> instantiates,
        string? entry) where T : class
    {
        var list = units.ToList();
        return (!string.IsNullOrEmpty(entry)
                   ? list.FirstOrDefault(u => string.Equals(name(u), entry, IdentifierComparison) && hasBody(u))
                   : null)
               ?? Roots(list, name, hasBody, instantiates).FirstOrDefault()
               ?? list.FirstOrDefault(hasBody);
    }

    private List<T> Roots<T>(List<T> units, Func<T, string> name, Func<T, bool> hasBody, Func<T, IEnumerable<string>> instantiates)
    {
        var bodies = units.Where(hasBody).ToList();
        var instantiated = bodies.SelectMany(instantiates).ToHashSet(Language.Names.Comparer);
        return [.. bodies.Where(u => !instantiated.Contains(name(u))).DistinctBy(name, Language.Names.Comparer)];
    }

    /// <summary>How identifiers (entity names, entry points) compare in this language.</summary>
    protected StringComparison IdentifierComparison => Language.Names.Comparison;
}
