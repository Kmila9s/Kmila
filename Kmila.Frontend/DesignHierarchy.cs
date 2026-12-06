using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Interpreter.Services;
using Interpreter.Synthesis;
using Diagnostic = Parser.Models.Diagnostic;
using DiagnosticSeverity = Parser.Models.DiagnosticSeverity;

namespace Kmila.Frontend;

/// <summary>
/// The units of a design and how its instances resolve (v3.2.4 H): each instance names a unit,
/// specialized by its generic map (non-leaf units too), so synthesis, the schematic and the
/// resource estimate walk the same hierarchy. One netlist per design, shared by all of them.
/// </summary>
/// <remarks>
/// Parsing never resets the engine registries (the build that loaded the design keeps them);
/// a file that does not parse, a generic map that does not bind and a specialization that does
/// not analyse are <see cref="Diagnostics"/> with the reason, never skipped in silence.
/// </remarks>
public sealed class DesignHierarchy
{
    private readonly record struct UnitOf(IHdlFrontend Frontend, ParsedUnit Unit, Entity Entity);

    private readonly Dictionary<string, UnitOf> _units = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IrDesign> _specialized = new(StringComparer.Ordinal);
    private readonly Dictionary<IrDesign, Netlist> _netlists = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrDesign, ResourceUsage> _self = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrDesign, ResourceUsage> _hierarchical = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrInstance, IrDesign?> _resolved = new(ReferenceEqualityComparer.Instance);
    private HashSet<string>? _instantiated;
    private readonly List<Diagnostic> _diagnostics = [];

    private readonly Interpreter.Synthesis.FabricProfile? _fabric;

    private DesignHierarchy(Interpreter.Synthesis.FabricProfile? fabric) => _fabric = fabric;

    /// <summary>
    /// Parses every HDL source of <paramref name="files"/> (each once) into one hierarchy; resources are
    /// estimated on <paramref name="fabric"/> (the device's; the generic fabric when null).
    /// </summary>
    public static DesignHierarchy Load(IEnumerable<string> files, CancellationToken cancellationToken = default, Interpreter.Synthesis.FabricProfile? fabric = null,
        IReadOnlyList<LibraryCompiler.Repositories.CompiledLibrary>? libraries = null)
    {
        var hierarchy = new DesignHierarchy(fabric);
        // A load of its own (v3.2.7 C1): the files are scanned (packages, entities, declared names) before each
        // is parsed, as the design load before it did; before C1 the parse read what that load left behind.
        var sources = HdlFiles(files).ToList();
        using var load = new Interpreter.Services.DesignContext().Enter();
        foreach (var group in sources.GroupBy(Frontends.ForPath))
        {
            if (libraries is { Count: > 0 }) group.Key.SeedLibraries(libraries); // the libraries the files import
            group.Key.ScanSources(group);
        }
        hierarchy.AddFiles(sources, cancellationToken);
        return hierarchy;
    }

    /// <summary>
    /// The hierarchy of a loaded design: its parsed unit first (its units win), then the units of the design's other
    /// sources (a child in another file, <c>entity work.full_adder</c>), estimated on <paramref name="fabric"/>.
    /// </summary>
    public static DesignHierarchy Of(DesignResult design, Interpreter.Synthesis.FabricProfile? fabric = null)
    {
        var hierarchy = Of(Frontends.For(design.Language), design.Unit
            ?? throw new ArgumentException($"the design of {design.SourcePath ?? "no source"} did not parse: it has no hierarchy", nameof(design)), fabric);
        using var load = design.Context.Enter(); // the other sources parse in the load that scanned them (v3.2.7 C1)
        hierarchy.AddFiles(HdlFiles(design.Sources.Where(f => !string.Equals(f, design.SourcePath, StringComparison.Ordinal))), default);
        return hierarchy;
    }

    /// <summary>The HDL sources of <paramref name="files"/>, each once.</summary>
    private static IEnumerable<string> HdlFiles(IEnumerable<string> files) =>
        files.Where(f => !string.IsNullOrWhiteSpace(f) && HdlLanguages.IsHdlSource(f)).Distinct();

    private void AddFiles(IEnumerable<string> files, CancellationToken cancellationToken)
    {
        foreach (var file in files)
        {
            var frontend = Frontends.ForPath(file);
            var unit = frontend.ParseFile(file, cancellationToken);
            if (unit.Error is { } error)
            {
                _diagnostics.Add(Warning(file, error is Parser.Models.ParserException p ? p.Line : 0,
                    $"\"{Path.GetFileName(file)}\" does not analyse ({error.Message}): an instance of its units counts as an interface only (no resources)"));
                continue;
            }
            Add(frontend, unit);
        }
    }

    /// <summary>
    /// The hierarchy of the units of one parsed text (<paramref name="frontend"/> produced it); resources are
    /// estimated on <paramref name="fabric"/> (the device's; the generic fabric when null).
    /// </summary>
    public static DesignHierarchy Of(IHdlFrontend frontend, ParsedUnit unit, Interpreter.Synthesis.FabricProfile? fabric = null)
    {
        var hierarchy = new DesignHierarchy(fabric);
        hierarchy.Add(frontend, unit);
        return hierarchy;
    }

    private void Add(IHdlFrontend frontend, ParsedUnit unit)
    {
        // The first unit of a name wins, unless it has no body and a later one has.
        foreach (var entity in unit.Entities.Where(e => e?.Name is not null))
            if (!_units.TryGetValue(entity.Name, out var known) || (known.Entity.Architecture is null && entity.Architecture is not null))
                _units[entity.Name] = new UnitOf(frontend, unit, entity);
    }

    /// <summary>What could not be read or specialized, with the reason (warnings: the rest of the hierarchy still counts).</summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>Each unit of the hierarchy (the one that counts for its name) with the parse it comes from, in the order first seen.</summary>
    public IEnumerable<(ParsedUnit Unit, Entity Entity)> Units => _units.Values.Select(u => (u.Unit, u.Entity));

    /// <summary>The unit named <paramref name="name"/> with its default generics, or null.</summary>
    public IrDesign? Find(string name) => _units.TryGetValue(name, out var u) ? u.Unit.IrOf(u.Entity) : null;

    /// <summary>True when some unit of the hierarchy instantiates <paramref name="unit"/>.</summary>
    public bool IsInstantiated(string unit) =>
        (_instantiated ??= _units.Values.SelectMany(u => u.Unit.IrOf(u.Entity).Instances).Select(i => i.Unit)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)).Contains(unit);

    /// <summary>
    /// The unit <paramref name="instance"/> elaborates: the named unit with the instance's generic
    /// map applied (re-analysed once per unit and generic values), or null when no unit of the
    /// hierarchy has that name.
    /// </summary>
    public IrDesign? Resolve(IrInstance instance)
    {
        if (!_resolved.TryGetValue(instance, out var resolved))
            _resolved[instance] = resolved = ResolveOnce(instance);
        return resolved;
    }

    private IrDesign? ResolveOnce(IrInstance instance)
    {
        if (!_units.TryGetValue(instance.Unit, out var u)) return null;
        var child = u.Unit.IrOf(u.Entity);
        var generics = GenericValues(instance, child);
        if (generics.Count == 0) return child;

        string key = u.Entity.Name.ToLowerInvariant() + "|" + string.Join(";", generics.OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => $"{g.Key.ToLowerInvariant()}={g.Value}"));
        if (_specialized.TryGetValue(key, out var known)) return known;

        var specialized = child;
        ParsedUnit? unit;
        using (u.Unit.Context.Enter()) unit = u.Frontend.SpecializeUnit(u.Unit.Source, u.Entity.Name, generics); // in its unit's load (C1)
        string where = $"instance \"{instance.Label}\" (line {instance.SourceLine}) of \"{u.Entity.Name}\" with {string.Join(", ", generics.Select(g => $"{g.Key} => {g.Value}"))}";
        if (unit is { Error: { } error })
            _diagnostics.Add(Warning(null, instance.SourceLine, $"{where}: the specialized unit does not analyse ({error.Message}); it counts with its default generics"));
        else if (unit is not null && u.Frontend.PickTop(unit.Entities, u.Entity.Name) is { } entity)
            specialized = unit.IrOf(entity);
        _specialized[key] = specialized;
        return specialized;
    }

    /// <summary>The generic map's values (formal → value as written), or none when it does not bind (a diagnostic says why).</summary>
    private Dictionary<string, string> GenericValues(IrInstance instance, IrDesign child)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (instance.Generics.Count == 0) return values;
        try
        {
            foreach (var (formal, actual) in instance.BindGenerics(child))
                if (actual.Kind != IrActualKind.Open)
                    values[formal.Name] = actual.Signal?.StaticValue ?? (actual.Value as IrConst)?.Text ?? actual.Text;
        }
        catch (InvalidOperationException e)
        {
            _diagnostics.Add(Warning(null, instance.SourceLine, $"{e.Message}; the instance counts with the default generics of \"{child.Name}\""));
            values.Clear();
        }
        return values;
    }

    /// <summary>The netlist of <paramref name="design"/> (synthesized once; its instances resolve in this hierarchy).</summary>
    public Netlist NetlistOf(IrDesign design)
    {
        if (!_netlists.TryGetValue(design, out var netlist))
            _netlists[design] = netlist = Synthesizer.Synthesize(design, Resolve);
        return netlist;
    }

    /// <summary>The resources of <paramref name="design"/> alone (its instances not counted).</summary>
    public ResourceUsage SelfOf(IrDesign design)
    {
        if (!_self.TryGetValue(design, out var usage))
            _self[design] = usage = ResourceEstimator.Estimate(NetlistOf(design), design, _fabric);
        return usage;
    }

    /// <summary>The resources of <paramref name="design"/> with one copy of each instance's subtree.</summary>
    public ResourceUsage HierarchicalOf(IrDesign design)
    {
        if (!_hierarchical.TryGetValue(design, out var usage))
            _hierarchical[design] = usage = ResourceEstimator.Hierarchical(design, SelfOf, Resolve);
        return usage;
    }

    /// <summary>True when some instance of <paramref name="design"/> resolves in this hierarchy (its figures aggregate a subtree).</summary>
    public bool Aggregates(IrDesign design) => design.Instances.Any(i => _units.ContainsKey(i.Unit));

    private static Diagnostic Warning(string? file, int line, string message) => new()
    {
        Severity = DiagnosticSeverity.Warning,
        Code = "HIERARCHY",
        File = file,
        Line = Math.Max(1, line),
        Message = message,
    };
}
