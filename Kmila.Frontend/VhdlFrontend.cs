using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Interpreter.Services;
using Parser.Models;

namespace Kmila.Frontend;

/// <summary>VHDL front-end over the existing engine (Debugger parser + Interpreter synthesis).</summary>
public sealed class VhdlFrontend : HdlFrontendBase
{
    public override HdlLanguage Language => HdlLanguages.Vhdl;

    /// <summary>
    /// The forms GHDL rejects that the declaration scan read in each file (a package's record
    /// field named <c>buffer</c>), by the file's text: the analysis of that text reports them
    /// with its own (rule 26), since the parse of the text does not read those declarations again.
    /// </summary>
    private readonly Dictionary<string, List<SkipDiagnostic>> _scanNotices = new(StringComparer.Ordinal);

    protected override void ScanCore(IEnumerable<string> files, Action<string>? log)
    {
        _scanNotices.Clear();
        PackageSubtypeScanner.ScanText(PackageSubtypeScanner.StandardDeclarations, "std.standard");
        // The generic packages of every file first: an instance may be in any file (C24b).
        var sources = files.ToList();
        var texts = new List<string>();
        foreach (var f in sources)
        {
            try { texts.Add(File.ReadAllText(f)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log?.Invoke($"[generic] {Path.GetFileName(f)}: {ex.Message}"); }
        }
        try { GenericPackages.Collect(texts); }
        catch (ParserException ex) { log?.Invoke($"[generic] {ex.Message}"); }
        ScanIeee2008(texts, log);
        // The design units of every file once (C13 notices; the elaboration reuses the same library).
        IReadOnlyList<SkipDiagnostic> unitNotices = [];
        try { unitNotices = SourceElaborator.DesignUnitNotices(sources); }
        catch (ParserException ex) { log?.Invoke($"[units] {ex.Message}"); }
        foreach (var f in sources)
        {
            var name = Path.GetFileName(f);
            try { EntityRegistry.Instance.ScanFile(f); }
            catch (Exception ex) { log?.Invoke($"[scan] {name}: {ex.Message}"); }
            int noticesFrom = SkipDiagnosticLog.Instance.Entries.Count;
            try { PackageSubtypeScanner.ScanFile(f); }
            catch (Exception ex) { log?.Invoke($"[subscan] {name}: {ex.Message}"); }
            KeepScanNotices(f, noticesFrom, unitNotices.Where(n => n.File == f), log);
            try
            {
                string text = GenericPackages.Read(f);
                PackageRegistry.Instance.RegisterDeclaredNamesFromSource(text);
                PackageRegistry.Instance.RegisterContextClauses(text);
            }
            catch (Exception ex)
            {
                // Best effort: names feed the undeclared-identifier check, use clauses the vector arithmetic.
                log?.Invoke($"[names] {name}: {ex.Message}");
            }
        }
    }

    private static readonly Regex UseIeeeRe = new(@"(?im)\buse\s+ieee\s*\.\s*([a-z_][a-z0-9_]*)", RegexOptions.Compiled);

    /// <summary>
    /// The IEEE 2008 packages read verbatim (C24b, <see cref="LibraryCompiler.Services.Ieee2008Sources"/>) that
    /// <paramref name="texts"/> use: their types, constants and subprogram bodies, like a package of the design.
    /// </summary>
    private static void ScanIeee2008(IReadOnlyList<string> texts, Action<string>? log)
    {
        var used = texts.SelectMany(t => UseIeeeRe.Matches(VhdlText.StripLineComments(t)).Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Each file once (math_real is needed by several), in the order the packages need them.
        var sources = LibraryCompiler.Services.Ieee2008Sources.Packages.Where(used.Contains)
            .SelectMany(LibraryCompiler.Services.Ieee2008Sources.Texts).DistinctBy(s => s.File).ToList();
        // fixed_pkg and float_pkg are instances of generic packages (C24b).
        try { GenericPackages.Collect(sources.Select(s => s.Text)); }
        catch (ParserException ex) { log?.Invoke($"[ieee2008] {ex.Message}"); }
        foreach (var (file, source) in sources)
        {
            try
            {
                string text = GenericPackages.Expand(source);
                PackageSubtypeScanner.ScanText(text, file);
                PackageRegistry.Instance.RegisterDeclaredNamesFromSource(text);
            }
            catch (ParserException ex) { log?.Invoke($"[ieee2008] {file}: {ex.Message}"); }
        }
    }

    private void KeepScanNotices(string file, int from, IEnumerable<SkipDiagnostic> unitNotices, Action<string>? log)
    {
        var entries = SkipDiagnosticLog.Instance.Entries;
        var conformance = Enumerable.Range(from, entries.Count - from).Select(i => entries[i]).Concat(unitNotices)
            .Where(e => e.Severity is SkipSeverity.NonConforming or SkipSeverity.Broken).ToList();
        if (conformance.Count == 0) return;
        try { _scanNotices[File.ReadAllText(file)] = conformance; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The scan read it a moment ago; if it cannot be read now its notices are only logged.
            log?.Invoke($"[subscan] {Path.GetFileName(file)}: {conformance.Count} notice(s) not attached ({ex.Message})");
        }
    }

    protected override ParsedUnit ParseCore(string source, IReadOnlyList<string> companions, CancellationToken cancellationToken)
    {
        Debugger.Repositories.Parser parser;
        ExceptionDispatchInfo? error = null;
        // Generic package instances become ordinary packages after the last line (C24b): every line keeps its number.
        try { parser = Debugger.Repositories.Parser.FromSource(GenericPackages.Expand(source)); }
        catch (ParserException ex)
        {
            parser = Debugger.Repositories.Parser.FromSource(source);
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
                ? SourceElaborator.CompanionUnits(companions, source)
                : ([], []);
            foreach (var text in entities) parser.Entities.AddRange(ParseUnit(text, [], cancellationToken));
            skipsFrom = Interpreter.Services.SkipDiagnosticLog.Instance.Entries.Count;
            parser.ParseFile(cancellationToken);
            skipsTo = Interpreter.Services.SkipDiagnosticLog.Instance.Entries.Count;
            foreach (var text in architectures) ParseUnit(text, parser.Entities, cancellationToken);
        }
        catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
        // What the parser skipped or stubbed in this text (v3.2.5 H): shown with the other
        // diagnostics (editor markers, kmila check). Notices of companion units are theirs.
        var skips = Interpreter.Services.SkipDiagnosticLog.Instance.Entries;
        skipsTo = skipsTo < 0 ? skips.Count : skipsTo;
        if (skipsFrom >= 0)
            for (int i = skipsFrom; i < skipsTo; i++)
                if (!skips.Take(i).Skip(skipsFrom).Contains(skips[i]))   // an expression compiled twice says it once
                    parser.Diagnostics.Add(skips[i].ToDiagnostic().OnText(skips[i].Subject, source));
        if (_scanNotices.TryGetValue(source, out var scanned))
            foreach (var notice in scanned)
                if (!parser.Diagnostics.Any(d => d.Code == notice.Code && d.Line == notice.Line))
                    parser.Diagnostics.Add(notice.ToDiagnostic().OnText(notice.Subject, source));
        foreach (var (library, line) in VhdlLibraryPreparer.MissingLibraryClauses(source))
            parser.Diagnostics.Add(new Diagnostic
            {
                Severity = DiagnosticSeverity.Warning, GhdlRejects = true, Code = "GHDL-LIBRARY-CLAUSE", Line = line, StartColumn = 1, EndColumn = 2, PositionKnown = true,
                Message = $"no declaration for \"{library.ToLowerInvariant()}\" (GHDL rejects this); Kmila declares `library {library};` implicitly for this `use` clause",
            }.OnText(library, source));
        if (error is null) parser.Diagnostics.AddRange(Interpreter.Ir.Vhdl.VhdlWaitRules.NeverSuspending(parser.Entities));
        return new ParsedUnit(source, parser.Entities, parser.Diagnostics, error);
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
        Interpreter.Ir.Vhdl.VhdlPorts.Resolve(design, path);

    protected override Interpreter.Ir.IrDesign Lower(Entity unit, ElaborationLineMap? lineMap) =>
        Interpreter.Ir.Vhdl.VhdlDesignAdapter.From(unit, lineMap);

    /// <summary>Parses a companion unit's text with <paramref name="seed"/> entities visible; returns its entities.</summary>
    private static List<Entity> ParseUnit(string text, List<Entity> seed, CancellationToken cancellationToken)
    {
        var unit = Debugger.Repositories.Parser.FromSource(text);
        unit.Entities.AddRange(seed);
        unit.ParseFile(cancellationToken);
        return unit.Entities;
    }

    public override string? ElaborateSource(IReadOnlyList<string> files, string entry) =>
        SourceElaborator.ElaborateOrNull(files, entry);

    public override ParsedUnit? SpecializeUnit(string source, string unit, IReadOnlyDictionary<string, string> generics,
        CancellationToken cancellationToken = default) =>
        SourceElaborator.SpecializeEntitySource(source, unit, generics) is { } text ? ParseSource(text, cancellationToken) : null;

    public override string? ResolveEntityName(IReadOnlyList<string> files, string entry) =>
        SourceElaborator.ResolveEntityName(files, entry);

    // GHDL's wording for `ghdl -e <unit>`.
    protected override string MissingTopMessage(string entry) => $"cannot find entity or configuration \"{entry}\"";
    protected override string TopWithoutBodyMessage(string name) => $"entity \"{name}\" has no architecture";

    private static readonly Regex PackageDeclRe =
        new(@"(?im)^\s*package\s+([a-z_][a-z0-9_]*)\s+is\b", RegexOptions.Compiled);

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
        var start = Regex.Match(source, $@"(?im)^\s*package\s+{escaped}\s+is\b");
        if (!start.Success) return null;
        var afterStart = source.Substring(start.Index);
        var end = Regex.Match(afterStart, $@"(?im)^\s*end(?:\s+{escaped})?\s*;");
        return end.Success ? afterStart.Substring(0, end.Index + end.Length) : null;
    }

    public override Task<IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary>?> PrepareLibrariesAsync(
        LibraryCompiler.Services.LibraryCompiler? compiler, IReadOnlyList<string> sources,
        CancellationToken cancellationToken = default) =>
        VhdlLibraryPreparer.PrepareAsync(compiler, sources, cancellationToken);

    /// <inheritdoc />
    public override void SeedLibraries(IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary> libraries) =>
        VhdlLibraryPreparer.Seed(libraries);
}
