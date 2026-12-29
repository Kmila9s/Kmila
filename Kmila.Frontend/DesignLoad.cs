using Interpreter.Ir;
using Interpreter.Vhdl.Analysis;

namespace Kmila.Frontend;

/// <summary>
/// One load of a design (v3.3.0 B): the registries its sources are scanned and parsed into, opaque outside the front-ends.
/// A caller passes it from <see cref="IHdlFrontend.ScanSources"/> to <see cref="IHdlFrontend.ParseFile(DesignLoad, string, CancellationToken)"/>
/// without seeing what a language keeps in it (VHDL: its <c>DesignContext</c>).
/// </summary>
public sealed class DesignLoad
{
    /// <summary>A new, empty load.</summary>
    public DesignLoad() : this(new DesignContext()) { }

    internal DesignLoad(DesignContext context) => Context = context;

    /// <summary>The VHDL registries of this load (the VHDL front-end's and the hierarchy's).</summary>
    internal DesignContext Context { get; }

    /// <summary>The text of the source file <paramref name="path"/>, read once while <see cref="ReadEachSourceOnce"/> is on.</summary>
    internal string SourceText(string path) => Context.SourceText(path);

    /// <summary>Until the result is disposed, <see cref="SourceText"/> reads each file of the load once (M20).</summary>
    internal IDisposable ReadEachSourceOnce() => Context.ReadEachSourceOnce();

    /// <summary>
    /// The design units the load's sources declare (M18: a <c>use work.x</c> that names none of them is GHDL's «unit not
    /// found»), set by <see cref="HdlFrontendBase.LoadDesign"/> and <see cref="HdlFrontendBase.AnalyzeEach"/>, which know every
    /// file of the project; null otherwise (a text parsed on its own, a load scanned part by part), where <c>work</c> is not
    /// checked.
    /// </summary>
    internal IReadOnlySet<string>? DeclaredUnits { get; set; }

    /// <summary>The stage <see cref="HdlFrontendBase.LoadDesign"/> is at (what a stopped load reports, <see cref="LoadCanceledException"/>).</summary>
    internal LoadStage Stage { get; set; }
}

/// <summary>The stages of a load (<see cref="IHdlFrontend.LoadDesign"/>) a caller's token can stop.</summary>
public enum LoadStage
{
    /// <summary>Reading the declarations of every source (packages, entities, names).</summary>
    Scan,
    /// <summary>Inlining the hierarchy and its generates into one design.</summary>
    Elaborate,
    /// <summary>Parsing the (elaborated) text into the design's units.</summary>
    Parse,
}

/// <summary>The words a message uses for a <see cref="LoadStage"/>.</summary>
public static class LoadStageText
{
    /// <summary>The stage as a message names it: <c>scan</c>, <c>elaboration</c> or <c>parse</c>.</summary>
    public static string Describe(this LoadStage stage) => stage switch
    {
        LoadStage.Scan => "scan",
        LoadStage.Elaborate => "elaboration",
        LoadStage.Parse => "parse",
        _ => stage.ToString(),
    };
}

/// <summary>
/// The caller's token stopped <see cref="IHdlFrontend.LoadDesign"/>; <see cref="Stage"/> says where, so a host can tell how far the
/// load got (a wall-clock limit, a user's stop).
/// </summary>
public sealed class LoadCanceledException(LoadStage stage, OperationCanceledException inner)
    : OperationCanceledException($"the load of the design was stopped during its {stage.Describe()} stage", inner, inner.CancellationToken)
{
    /// <summary>The stage the load was at when its token stopped it.</summary>
    public LoadStage Stage { get; } = stage;
}

/// <summary>
/// One design unit of a parse, as a caller outside the front-end sees it (v3.3.0 B): its name, whether it has a body
/// (an architecture, a module body), its port count, and its language-neutral form, lowered when first asked for.
/// </summary>
public sealed class DesignUnit
{
    private readonly ParsedUnit _parse;

    internal DesignUnit(ParsedUnit parse, Entity entity)
    {
        _parse = parse;
        Entity = entity;
    }

    /// <summary>The VHDL entity this unit is (the front-end's view).</summary>
    internal Entity Entity { get; }

    /// <summary>The unit's name as declared.</summary>
    public string Name => Entity.Name;

    /// <summary>True when the unit has a body (VHDL: an architecture); a unit without one is an interface only.</summary>
    public bool HasBody => Entity.Architecture is not null;

    /// <summary>How many ports the unit declares.</summary>
    public int PortCount => Entity.Ports.Count;

    /// <summary>The unit in the language-neutral IR (without a body, its interface); lowered once, when first read.</summary>
    public IrDesign Design => _parse.IrOf(Entity);
}

/// <summary>
/// The libraries a design's sources import, compiled by <see cref="HdlLibraries.PrepareAsync"/> (v3.3.0 B, v3.3.1 A3): opaque outside
/// the front-ends; a load seeds them into its registries (<see cref="DesignRequest.Libraries"/>).
/// </summary>
public sealed class PreparedLibraries
{
    internal PreparedLibraries(IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary> compiled) => Compiled = compiled;

    /// <summary>How many libraries were compiled.</summary>
    public int Count => Compiled.Count;

    /// <summary>Each compiled library with the symbols it publishes (the UI's library tree, v3.3.1 A3).</summary>
    public IReadOnlyList<HdlLibraryView> Catalog => [.. Compiled.Select(l =>
        new HdlLibraryView(l.LibraryName, [.. l.Functions.Select(s => new HdlLibrarySymbol(s.Kind.ToString(), s.Name))]))];

    /// <summary>These libraries followed by <paramref name="other"/>'s (another language's).</summary>
    internal PreparedLibraries With(PreparedLibraries other) => new([.. Compiled, .. other.Compiled]);

    /// <summary>The compiled VHDL libraries: kept for the UI's library tree until it reads <see cref="Catalog"/> (UI queue P19; v3.3.0 B).</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary> Compiled { get; }

    /// <summary>The libraries of <paramref name="compiled"/>, or null when nothing was compiled (null).</summary>
    internal static PreparedLibraries? Of(IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary>? compiled) =>
        compiled is null ? null : new PreparedLibraries(compiled);
}
