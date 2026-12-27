using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Parser.Models;
using Interpreter.Vhdl.Analysis;

namespace Kmila.Frontend;

/// <summary>VHDL front-end over the existing engine (Debugger parser + Interpreter synthesis).</summary>
public sealed class VhdlFrontend : HdlFrontendBase
{
    public override HdlLanguage Language => HdlLanguages.Vhdl;

    protected override void ScanCore(DesignLoad designLoad, IEnumerable<string> files, Action<string>? log)
    {
        var load = Analysis(designLoad);
        ScanStandard(load);
        // The generic packages of every file first: an instance may be in any file (C24b).
        var sources = files.ToList();
        var texts = new List<string>();
        foreach (var f in sources)
        {
            try { texts.Add(File.ReadAllText(f)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log?.Invoke($"[generic] {Path.GetFileName(f)}: {ex.Message}"); }
        }
        try { GenericPackages.Collect(load, texts); }
        catch (ParserException ex) { log?.Invoke($"[generic] {ex.Message}"); }
        ScanIeee2008(load, texts, log);
        // The design units of every file once (C13 notices; the elaboration reuses the same library).
        IReadOnlyList<SkipDiagnostic> unitNotices = [];
        try { unitNotices = SourceElaborator.DesignUnitNotices(load, sources); }
        catch (ParserException ex) { log?.Invoke($"[units] {ex.Message}"); }
        foreach (var f in sources)
        {
            load.ThrowIfCancellationRequested();
            var name = Path.GetFileName(f);
            try { load.Entities.ScanFile(f); }
            catch (Exception ex) when (ex is not RegexMatchTimeoutException) { log?.Invoke($"[scan] {name}: {ex.Message}"); }
            int noticesFrom = load.Diagnostics.Entries.Count;
            try { PackageSubtypeScanner.ScanFile(load, f); }
            catch (Exception ex) when (ex is not RegexMatchTimeoutException) { log?.Invoke($"[subscan] {name}: {ex.Message}"); }
            KeepScanNotices(load, f, noticesFrom, unitNotices.Where(n => n.File == f), log);
            try { RegisterNames(load, GenericPackages.Read(load, f)); }
            catch (Exception ex) when (ex is not RegexMatchTimeoutException)
            {
                // Best effort (a text no scan can read in time is the design's error, LoadDesign): names feed the undeclared-identifier check, use clauses the vector arithmetic.
                log?.Invoke($"[names] {name}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// The declarations of one text read on its own (<see cref="HdlFrontendBase.ParseSource(string, CancellationToken)"/>):
    /// <c>std.standard</c>, the IEEE 2008 packages it uses, and its own packages and declared names — what a load of
    /// its project gives a file, for a text that has no project.
    /// </summary>
    protected override void ScanTextCore(DesignLoad designLoad, string source, Action<string>? log)
    {
        var load = Analysis(designLoad);
        ScanStandard(load);
        try { GenericPackages.Collect(load, [source]); }
        catch (ParserException ex) { log?.Invoke($"[generic] {ex.Message}"); }
        ScanIeee2008(load, [source], log);
        try
        {
            string text = GenericPackages.Expand(load, source);
            PackageSubtypeScanner.ScanText(load, text, InMemorySource);
            RegisterNames(load, text);
        }
        catch (Exception ex) when (ex is not RegexMatchTimeoutException) { log?.Invoke($"[subscan] {ex.Message}"); }
    }

    /// <summary>The name an in-memory text is scanned under (as <see cref="DesignLibrary"/> calls it).</summary>
    private const string InMemorySource = "<source>";

    /// <summary>The predefined declarations of <c>std.standard</c> Kmila reads as text (<c>file_open_kind</c>, …).</summary>
    /// <summary>
    /// The VHDL registries of <paramref name="load"/>, reading VHDL sources only (v3.3.0 C, R1: the design library takes
    /// the language's rule, <see cref="HdlLanguage.ReadsSource"/>, instead of its own extension list).
    /// </summary>
    private DesignContext Analysis(DesignLoad load)
    {
        load.Context.ReadsSource ??= Language.ReadsSource;
        return load.Context;
    }

    private static void ScanStandard(DesignContext load) =>
        PackageSubtypeScanner.ScanText(load, PackageSubtypeScanner.StandardDeclarations, "std.standard");

    /// <summary>The names <paramref name="text"/> declares (the undeclared-identifier check) and its use clauses (the vector arithmetic).</summary>
    private static void RegisterNames(DesignContext load, string text)
    {
        load.Packages.RegisterDeclaredNamesFromSource(text);
        load.Packages.RegisterContextClauses(text);
    }

    private static readonly Regex UseIeeeRe = new(@"(?im)\buse\s+ieee\s*\.\s*([a-z_][a-z0-9_]*)", RegexOptions.Compiled);

    /// <summary>
    /// The IEEE 2008 packages read verbatim (C24b, <see cref="LibraryCompiler.Services.Ieee2008Sources"/>) that
    /// <paramref name="texts"/> use: their types, constants and subprogram bodies, like a package of the design.
    /// </summary>
    private static void ScanIeee2008(DesignContext load, IReadOnlyList<string> texts, Action<string>? log)
    {
        var used = texts.SelectMany(t => UseIeeeRe.Matches(VhdlText.StripLineComments(t)).Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Each file once (math_real is needed by several), in the order the packages need them.
        var sources = LibraryCompiler.Services.Ieee2008Sources.Packages.Where(used.Contains)
            .SelectMany(LibraryCompiler.Services.Ieee2008Sources.Texts).DistinctBy(s => s.File).ToList();
        // fixed_pkg and float_pkg are instances of generic packages (C24b).
        try { GenericPackages.Collect(load, sources.Select(s => s.Text)); }
        catch (ParserException ex) { log?.Invoke($"[ieee2008] {ex.Message}"); }
        foreach (var (file, source) in sources)
        {
            try
            {
                string text = GenericPackages.Expand(load, source);
                PackageSubtypeScanner.ScanText(load, text, file);
                load.Packages.RegisterDeclaredNamesFromSource(text);
            }
            catch (ParserException ex) { log?.Invoke($"[ieee2008] {file}: {ex.Message}"); }
        }
    }

    private static void KeepScanNotices(DesignContext load, string file, int from, IEnumerable<SkipDiagnostic> unitNotices, Action<string>? log)
    {
        var entries = load.Diagnostics.Entries;
        var conformance = Enumerable.Range(from, entries.Count - from).Select(i => entries[i]).Concat(unitNotices)
            .Where(e => e.Severity is SkipSeverity.NonConforming or SkipSeverity.Broken).ToList();
        if (conformance.Count == 0) return;
        try { load.ScanNotices[File.ReadAllText(file)] = conformance; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The scan read it a moment ago; if it cannot be read now its notices are only logged.
            log?.Invoke($"[subscan] {Path.GetFileName(file)}: {conformance.Count} notice(s) not attached ({ex.Message})");
        }
    }

    protected override ParsedUnit ParseCore(DesignLoad designLoad, string source, IReadOnlyList<string> companions, CancellationToken cancellationToken)
    {
        var load = Analysis(designLoad);
        Debugger.Repositories.Parser parser;
        ExceptionDispatchInfo? error = null;
        // Generic package instances become ordinary packages after the last line (C24b): every line keeps its number.
        try { parser = Debugger.Repositories.Parser.FromSource(load, GenericPackages.Expand(load, source)); }
        catch (ParserException ex)
        {
            parser = Debugger.Repositories.Parser.FromSource(load, source);
            error = ExceptionDispatchInfo.Capture(ex);
        }
        int skipsFrom = -1, skipsTo = -1;
        if (error is null)
        try
        {
            // G21: units of other files this text needs — the entity of an
            // architecture declared elsewhere is parsed first and seeded, and the
            // selected architecture of an entity declared here without one is
            // parsed against it afterwards (line numbers stay this text's own).
            var (entities, architectures) = companions.Count > 0
                ? SourceElaborator.CompanionUnits(load, companions, source)
                : ([], []);
            foreach (var text in entities) parser.Entities.AddRange(ParseUnit(load, text, [], cancellationToken));
            skipsFrom = load.Diagnostics.Entries.Count;
            parser.ParseFile(cancellationToken);
            skipsTo = load.Diagnostics.Entries.Count;
            foreach (var text in architectures) ParseUnit(load, text, parser.Entities, cancellationToken);
        }
        catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        // What the parser skipped or stubbed in this text (v3.2.5 H): shown with the other
        // diagnostics (editor markers, kmila check). Notices of companion units are theirs.
        var skips = load.Diagnostics.Entries;
        skipsTo = skipsTo < 0 ? skips.Count : skipsTo;
        if (skipsFrom >= 0)
            for (int i = skipsFrom; i < skipsTo; i++)
                if (!skips.Take(i).Skip(skipsFrom).Contains(skips[i]))   // an expression compiled twice says it once
                    parser.Diagnostics.Add(skips[i].ToDiagnostic().OnText(skips[i].Subject, source));
        if (load.ScanNotices.TryGetValue(source, out var scanned))
            foreach (var notice in scanned)
                if (!parser.Diagnostics.Any(d => d.Code == notice.Code && d.Line == notice.Line))
                    parser.Diagnostics.Add(notice.ToDiagnostic().OnText(notice.Subject, source));
        foreach (var (library, line) in VhdlLibraryPreparer.MissingLibraryClauses(source))
            parser.Diagnostics.Add(new Diagnostic
            {
                Severity = DiagnosticSeverity.Warning, GhdlRejects = true, Code = "GHDL-LIBRARY-CLAUSE", Line = line, StartColumn = 1, EndColumn = 2, PositionKnown = true,
                Message = $"no declaration for \"{library.ToLowerInvariant()}\" (GHDL rejects this); Kmila declares `library {library};` implicitly for this `use` clause",
            }.OnText(library, source));
        foreach (var (unit, line, column, reason) in VhdlLibraryPreparer.UnknownUnits(source, designLoad.DeclaredUnits))
            parser.Diagnostics.Add(new Diagnostic
            {
                Severity = DiagnosticSeverity.Warning, GhdlRejects = true, Code = "GHDL-UNKNOWN-UNIT", Line = line,
                StartColumn = column, EndColumn = column + unit.Length, PositionKnown = true, Subject = unit,
                Message = $"{reason} (GHDL rejects this); Kmila runs the design without it",
            });
        if (error is null) parser.Diagnostics.AddRange(Interpreter.Vhdl.Lowering.VhdlWaitRules.NeverSuspending(parser.Entities));
        return new ParsedUnit(designLoad, source, parser.Entities, parser.Diagnostics, error);
    }

    /// <summary>
    /// A VHDL literal for a stimulus or an initial value: on a <c>std_logic</c> or logic-vector
    /// port the quotes are dropped (<c>'1'</c>, <c>"0101"</c>), as the port's object reads them; any
    /// other port, and a part of a port, keeps the text as written (what the engine wrote before
    /// v3.2.5 D3, so a run takes the same value).
    /// </summary>
    public override Interpreter.Ir.IrValue ParseValue(Interpreter.Ir.IrSignal signal, Interpreter.Ir.IrPath? part, string text)
    {
        if (part is not null) return Interpreter.Ir.IrValues.Of(text, Interpreter.Ir.IrTypeKind.Unknown);
        string literal = signal.Type is Interpreter.Ir.IrTypeKind.Logic or Interpreter.Ir.IrTypeKind.LogicVector
            ? text.Replace("\"", "", StringComparison.Ordinal).Replace("'", "", StringComparison.Ordinal)
            : text;
        return Interpreter.Ir.IrValues.Of(literal, signal.Type, signal.EnumLiterals);
    }

    /// <inheritdoc />
    public override Interpreter.Ir.IrPortRef? ResolvePort(Interpreter.Ir.IrDesign design, string path) =>
        Interpreter.Vhdl.Lowering.VhdlPorts.Resolve(design, path);

    /// <inheritdoc />
    /// <remarks>The parser's hot-path counters of the design's load (v3.2.7 C1), when <c>ParseProfile</c> is enabled.</remarks>
    public override string? LoadCounters(Interpreter.Ir.IrDesign design) =>
        Parser.Services.ParseProfile.Enabled && design.Runtime is DesignContext load ? load.Parser.Profile.Summarize() : null;

    protected override Interpreter.Ir.IrDesign Lower(Entity unit, ElaborationLineMap? lineMap) =>
        Interpreter.Vhdl.Lowering.VhdlDesignAdapter.From(unit, lineMap);

    /// <summary>
    /// Parses a companion unit's text with <paramref name="seed"/> entities visible; returns its entities. The text comes
    /// without its context clause, so its units see every package (v3.2.7 C8).
    /// </summary>
    private static List<Entity> ParseUnit(DesignContext load, string text, List<Entity> seed, CancellationToken cancellationToken)
    {
        var unit = Debugger.Repositories.Parser.FromSource(load, text, knowsContext: false);
        unit.Entities.AddRange(seed);
        unit.ParseFile(cancellationToken);
        return unit.Entities;
    }

    protected override string? ElaborateCore(DesignLoad load, IReadOnlyList<string> files, string entry) =>
        SourceElaborator.ElaborateOrNull(Analysis(load), files, entry);

    protected override int NoticeMark(DesignLoad load) => Analysis(load).Diagnostics.Entries.Count;

    protected override IEnumerable<Diagnostic> NoticesSince(DesignLoad load, int mark)
    {
        var entries = Analysis(load).Diagnostics.Entries;
        var texts = new Dictionary<string, string?>(StringComparer.Ordinal);   // each file read once
        for (int i = mark; i < entries.Count; i++)
        {
            var notice = entries[i].ToDiagnostic();
            string? text = entries[i].File is not { } file ? null
                : texts.TryGetValue(file, out var known) ? known : texts[file] = File.Exists(file) ? File.ReadAllText(file) : null;
            yield return text is null ? notice : notice.OnText(entries[i].Subject, text);
        }
    }

    /// <inheritdoc />
    public override ParsedUnit? SpecializeUnit(DesignLoad load, string source, string unit, IReadOnlyDictionary<string, string> generics,
        CancellationToken cancellationToken = default) =>
        SourceElaborator.SpecializeEntitySource(Analysis(load), source, unit, generics) is { } text ? ParseSource(load, text, cancellationToken) : null;

    protected override string? ResolveEntityNameCore(DesignLoad load, IReadOnlyList<string> files, string entry) =>
        SourceElaborator.ResolveEntityName(Analysis(load), files, entry);

    // GHDL's wording for `ghdl -e <unit>`.
    protected override string MissingTopMessage(string entry) => $"cannot find entity or configuration \"{entry}\"";
    protected override string TopWithoutBodyMessage(string name) => $"entity \"{name}\" has no architecture";

    /// <inheritdoc />
    public override bool DeclaresTop(string source, string name) =>
        Regex.IsMatch(Parser.Models.VhdlText.StripLineComments(source ?? string.Empty),
            $@"(?im)^\s*(?:entity\s+{Regex.Escape(name)}\s+is|configuration\s+{Regex.Escape(name)}\s+of)\b", RegexOptions.None, RegexLimits.Timeout);

    private static readonly Regex PackageDeclRe =
        new(@"(?im)^\s*package\s+([a-z_][a-z0-9_]*)\s+is\b", RegexOptions.Compiled, RegexLimits.Timeout);

    private static readonly Regex UnitDeclRe =
        new(@"(?im)^\s*(?:entity|package|configuration|context)\s+(?!body\b)([a-z][a-z0-9_]*)\s+(?:is|of)\b", RegexOptions.Compiled, RegexLimits.Timeout);

    private static readonly Regex WordRe = new(@"(?i)\b[a-z][a-z0-9_]*\b", RegexOptions.Compiled);

    /// <inheritdoc />
    protected override IReadOnlyList<string> UnitNames(string text) =>
        [.. UnitDeclRe.Matches(Parser.Models.VhdlText.StripLineComments(text)).Select(m => m.Groups[1].Value)];

    /// <inheritdoc />
    protected override IEnumerable<string> Words(string text) =>
        WordRe.Matches(Parser.Models.VhdlText.StripLineComments(text)).Select(m => m.Value);

    /// <summary>Every <c>package X is</c> name; <c>package body X is</c> is skipped.</summary>
    public override IReadOnlyList<string> DeclaredLibraryUnits(string source) =>
        PackageDeclRe.Matches(source ?? string.Empty)
            .Select(m => m.Groups[1].Value)
            .Where(n => !string.Equals(n, "body", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// From <c>package &lt;name&gt; is</c> through its closing <c>end [&lt;name&gt;];</c>
    /// (VHDL allows the trailing identifier or a bare <c>end;</c>).
    /// </summary>
    public override string? LibraryUnitText(string source, string name)
    {
        var escaped = Regex.Escape(name);
        var start = Regex.Match(source, $@"(?im)^\s*package\s+{escaped}\s+is\b", RegexOptions.None, RegexLimits.Timeout);
        if (!start.Success) return null;
        var afterStart = source.Substring(start.Index);
        var end = Regex.Match(afterStart, $@"(?im)^\s*end(?:\s+{escaped})?\s*;", RegexOptions.None, RegexLimits.Timeout);
        return end.Success ? afterStart.Substring(0, end.Index + end.Length) : null;
    }

    /// <inheritdoc />
    public override void SeedLibraries(DesignLoad load, PreparedLibraries libraries) =>
        VhdlLibraryPreparer.Seed(Analysis(load), libraries.Compiled);
}
