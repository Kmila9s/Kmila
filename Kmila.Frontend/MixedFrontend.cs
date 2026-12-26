namespace Kmila.Frontend;

/// <summary>
/// The front-end of a design whose sources are in more than one language (C25): each file is
/// analysed by the front-end of its own language, and a design is loaded by the front-end of the
/// language that declares its top unit, over that language's files. A unit of one language
/// instantiating a unit of another needs a shared elaboration of both front-ends' IR (Phase 3,
/// with SystemVerilog); until then such an instance is reported by the top's front-end as a unit
/// it does not find, and the error names where the foreign unit is declared.
/// </summary>
internal sealed class MixedFrontend : IHdlFrontend
{
    private readonly HdlRegistry _registry;
    private readonly IReadOnlyList<IHdlFrontend> _parts;

    /// <param name="registry">The registry the parts come from: a file's front-end is looked up in it.</param>
    /// <param name="parts">One front-end per language of the design, in the order their languages first appear.</param>
    public MixedFrontend(HdlRegistry registry, IReadOnlyList<IHdlFrontend> parts)
    {
        if (parts.Count < 2) throw new ArgumentException("a mixed-language design has at least two languages", nameof(parts));
        _registry = registry;
        _parts = parts;
    }

    // The text-only operations (a source without a path) go to the first language's front-end.
    private IHdlFrontend Primary => _parts[0];

    /// <inheritdoc/>
    public HdlLanguage Language => Primary.Language;

    private IReadOnlyList<string> FilesOf(IHdlFrontend part, IEnumerable<string>? files) =>
        (files ?? []).Where(part.Language.Owns).ToList();

    /// <summary>
    /// The front-end whose files declare <paramref name="entry"/> (the first language's when none or no entry), read from
    /// the files' text (<see cref="IHdlFrontend.DeclaresTop"/>): the design is then scanned once, by its owner's load
    /// (v3.3.1 A4, S5; before, each part analysed its files in a throw-away load first).
    /// </summary>
    private IHdlFrontend OwnerOf(IReadOnlyList<string> files, string? entry) =>
        string.IsNullOrEmpty(entry) ? _parts.FirstOrDefault(p => FilesOf(p, files).Count > 0) ?? Primary
        : _parts.FirstOrDefault(p => FilesOf(p, files).Any(f => Text(f) is { } text && p.DeclaresTop(text, entry))) ?? Primary;

    /// <summary>The text of <paramref name="file"/>; null when it cannot be read (its load reports why).</summary>
    private static string? Text(string file)
    {
        try { return File.ReadAllText(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best effort: the owner's load reads the file again and fails with the reason; here it only does not declare the top.
            System.Diagnostics.Trace.TraceWarning($"[mixed] {file} could not be read ({e.Message}); it is not searched for the top unit");
            return null;
        }
    }

    /// <inheritdoc/>
    public DesignResult LoadDesign(DesignRequest request, CancellationToken cancellationToken = default)
    {
        var files = request.Files ?? DiscoverSources(request.Root ?? Directory.GetCurrentDirectory(), request.Recursive);
        var owner = OwnerOf(files, request.Entry);
        return owner.LoadDesign(request with { Files = FilesOf(owner, files) }, cancellationToken);
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> DeclaredLibraryUnits(string source) => Primary.DeclaredLibraryUnits(source);

    /// <inheritdoc/>
    public string? LibraryUnitText(string source, string name) => Primary.LibraryUnitText(source, name);

    /// <inheritdoc/>
    public IReadOnlyList<string> DiscoverSources(string root, bool recursive = true) =>
        _parts.SelectMany(p => p.DiscoverSources(root, recursive)).Distinct().ToList();

    /// <inheritdoc/>
    public void ScanSources(DesignLoad load, IEnumerable<string> files, Action<string>? log = null)
    {
        var all = files.ToList();
        foreach (var part in _parts) part.ScanSources(load, FilesOf(part, all), log);
    }

    /// <inheritdoc/>
    public bool DeclaresTop(string source, string name) => _parts.Any(p => p.DeclaresTop(source, name));

    /// <inheritdoc/>
    public ParsedUnit ParseSource(string source, CancellationToken cancellationToken = default) => Primary.ParseSource(source, cancellationToken);

    /// <inheritdoc/>
    public ParsedUnit ParseSource(DesignLoad load, string source, CancellationToken cancellationToken = default) =>
        Primary.ParseSource(load, source, cancellationToken);

    /// <inheritdoc/>
    public ParsedUnit ParseFile(DesignLoad load, string path, CancellationToken cancellationToken = default) =>
        _registry.ForPath(path).ParseFile(load, path, cancellationToken);

    /// <inheritdoc/>
    public DesignUnit? PickTop(IEnumerable<DesignUnit> units, string? entry) => Primary.PickTop(units, entry);

    /// <inheritdoc />
    public IReadOnlyList<DesignUnit> Roots(IEnumerable<DesignUnit> units) => Primary.Roots(units);

    /// <inheritdoc/>
    public Interpreter.Vhdl.Analysis.Entity? PickTop(IEnumerable<Interpreter.Vhdl.Analysis.Entity> entities, string? entry) => Primary.PickTop(entities, entry);

    /// <inheritdoc/>
    public ParsedUnit? SpecializeUnit(DesignLoad load, string source, string unit, IReadOnlyDictionary<string, string> generics,
        CancellationToken cancellationToken = default) =>
        Primary.SpecializeUnit(load, source, unit, generics, cancellationToken);

    /// <inheritdoc/>
    public Interpreter.Ir.IrValue ParseValue(Interpreter.Ir.IrSignal signal, Interpreter.Ir.IrPath? part, string text) =>
        Primary.ParseValue(signal, part, text);

    /// <inheritdoc />
    public Interpreter.Ir.IrPortRef? ResolvePort(Interpreter.Ir.IrDesign design, string path) =>
        Primary.ResolvePort(design, path);

    /// <inheritdoc />
    public string? LoadCounters(Interpreter.Ir.IrDesign design) => Primary.LoadCounters(design);

    /// <inheritdoc />
    public string? ElaborateSource(IReadOnlyList<string> files, string entry)
    {
        var owner = OwnerOf(files, entry);
        return owner.ElaborateSource(FilesOf(owner, files), entry);
    }

    /// <inheritdoc />
    /// <remarks>The front-end of the design's language flattens it (a design is loaded by one language's front-end).</remarks>
    public ParsedUnit? Flatten(DesignResult design, string top, CancellationToken cancellationToken = default) =>
        _registry.For(design.Language).Flatten(design, top, cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(IReadOnlyList<string> files, CancellationToken cancellationToken = default) =>
        AnalyzeEach(files, [], cancellationToken);

    /// <inheritdoc/>
    /// <remarks>Each language's part gets its own files and the implicit sources (each keeps those of its language).</remarks>
    public IReadOnlyList<(string File, ParsedUnit Unit)> AnalyzeEach(IReadOnlyList<string> files, IReadOnlyList<ImplicitSource> implicitSources,
        CancellationToken cancellationToken = default)
    {
        var byFile = _parts.SelectMany(p => p.AnalyzeEach(FilesOf(p, files), implicitSources, cancellationToken)).ToDictionary(a => a.File, a => a.Unit);
        return files.Where(byFile.ContainsKey).Select(f => (f, byFile[f])).ToList();
    }
}
