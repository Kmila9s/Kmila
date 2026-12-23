using Interpreter.Ir;
using Interpreter.Ir.Expressions;
using Interpreter.Synthesis;
using Interpreter.Vhdl.Analysis;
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
/// a declaration the scan could not register, a file that does not parse, a generic map that does not bind and a
/// specialization that does not analyse are <see cref="Diagnostics"/> with the reason, never skipped in silence.
/// </remarks>
public sealed class DesignHierarchy
{
    private readonly record struct UnitOf(IHdlFrontend Frontend, ParsedUnit Unit, DesignUnit Design)
    {
        public Entity Entity => Design.Entity;
    }

    private readonly Dictionary<string, UnitOf> _units;
    private readonly Dictionary<string, IrDesign> _specialized = new(StringComparer.Ordinal);
    private readonly Dictionary<IrDesign, Netlist> _netlists = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrDesign, ResourceUsage> _self = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrDesign, ResourceUsage> _hierarchical = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrDesign, (Netlist Netlist, int KeptLuts)> _flat = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IrDesign> _flattening = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IrInstance, IrDesign?> _resolved = new(ReferenceEqualityComparer.Instance);
    private HashSet<string>? _instantiated;
    private readonly List<Diagnostic> _diagnostics = [];

    private readonly Interpreter.Synthesis.FabricProfile? _fabric;

    private DesignHierarchy(Interpreter.Synthesis.FabricProfile? fabric, IrNames names)
    {
        _fabric = fabric;
        Names = names;
        _units = new(names.Comparer);
    }

    /// <summary>How the hierarchy compares unit, architecture and generic names (G45): case-sensitive as soon as one of its languages is.</summary>
    public IrNames Names { get; }

    /// <summary>
    /// Parses every HDL source of <paramref name="files"/> (each once) into one hierarchy; resources are
    /// estimated on <paramref name="fabric"/> (the device's; the generic fabric when null).
    /// </summary>
    public static DesignHierarchy Load(IEnumerable<string> files, CancellationToken cancellationToken = default, Interpreter.Synthesis.FabricProfile? fabric = null)
    {
        // A load of its own (v3.2.7 C1): the files are scanned (packages, entities, declared names) before each
        // is parsed, as the design load before it did; before C1 the parse read what that load left behind.
        var sources = HdlFiles(files).ToList();
        var hierarchy = new DesignHierarchy(fabric, HdlLanguages.NamesOf(sources.Select(f => Frontends.ForPath(f).Language)));
        var load = new DesignLoad();
        var scanLog = new List<string>();
        foreach (var group in sources.GroupBy(Frontends.ForPath))
            group.Key.ScanSources(load, group, scanLog.Add);
        hierarchy.AddScanWarnings(scanLog);
        hierarchy.AddFiles(load, sources, cancellationToken);
        return hierarchy;
    }

    /// <summary>
    /// The hierarchy of a loaded design: its parsed unit first (its units win), then the units of the design's other
    /// sources (a child in another file, <c>entity work.full_adder</c>), estimated on <paramref name="fabric"/>.
    /// </summary>
    public static DesignHierarchy Of(DesignResult design, Interpreter.Synthesis.FabricProfile? fabric = null, CancellationToken cancellationToken = default)
    {
        var others = HdlFiles(design.Sources.Where(f => !string.Equals(f, design.SourcePath, StringComparison.Ordinal))).ToList();
        var hierarchy = new DesignHierarchy(fabric, HdlLanguages.NamesOf(others.Select(f => Frontends.ForPath(f).Language).Append(design.Language)));
        hierarchy.Add(Frontends.For(design.Language), design.Unit
            ?? throw new ArgumentException($"the design of {design.SourcePath ?? "no source"} did not parse: it has no hierarchy", nameof(design)));
        // What the load's scan could not register, as Load reports it; the other sources parse in the load that scanned them (v3.2.7 C1).
        hierarchy.AddScanWarnings(design.ScanLog);
        hierarchy.AddFiles(design.Load, others, cancellationToken);
        return hierarchy;
    }

    /// <summary>A warning per declaration of the project the scan could not register (its log lines).</summary>
    private void AddScanWarnings(IEnumerable<string> scanLog) =>
        _diagnostics.AddRange(scanLog.Select(line => HdlFrontendBase.ScanIncomplete("the project", line)));

    /// <summary>The HDL sources of <paramref name="files"/>, each once.</summary>
    private static IEnumerable<string> HdlFiles(IEnumerable<string> files) =>
        files.Where(f => !string.IsNullOrWhiteSpace(f) && HdlLanguages.IsHdlSource(f)).Distinct();

    private void AddFiles(DesignLoad load, IEnumerable<string> files, CancellationToken cancellationToken)
    {
        foreach (var file in files)
        {
            var frontend = Frontends.ForPath(file);
            var unit = frontend.ParseFile(load, file, cancellationToken);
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
    /// The same units estimated on <paramref name="fabric"/> (v3.2.8 S6): the fabric only prices the netlists, so another
    /// FPGA reuses what this hierarchy analysed (and what it could not read) instead of parsing the sources again.
    /// </summary>
    public DesignHierarchy WithFabric(Interpreter.Synthesis.FabricProfile? fabric)
    {
        var copy = new DesignHierarchy(fabric, Names);
        foreach (var (name, unit) in _units) copy._units[name] = unit;
        copy._diagnostics.AddRange(_diagnostics);
        return copy;
    }

    /// <summary>
    /// The hierarchy of the units of one parsed text (<paramref name="frontend"/> produced it); resources are
    /// estimated on <paramref name="fabric"/> (the device's; the generic fabric when null).
    /// </summary>
    public static DesignHierarchy Of(IHdlFrontend frontend, ParsedUnit unit, Interpreter.Synthesis.FabricProfile? fabric = null)
    {
        var hierarchy = new DesignHierarchy(fabric, frontend.Language.Names);
        hierarchy.Add(frontend, unit);
        return hierarchy;
    }

    private void Add(IHdlFrontend frontend, ParsedUnit unit)
    {
        // The first unit of a name wins, unless it has no body and a later one has.
        foreach (var design in unit.Units.Where(u => u.Name is not null))
            if (!_units.TryGetValue(design.Name, out var known) || (!known.Design.HasBody && design.HasBody))
                _units[design.Name] = new UnitOf(frontend, unit, design);
    }

    /// <summary>What could not be read or specialized, with the reason (warnings: the rest of the hierarchy still counts).</summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>Each unit of the hierarchy (the one that counts for its name) with the parse it comes from, in the order first seen:
    /// VHDL view of <see cref="DesignUnits"/>, kept for the UI until it moves to <see cref="DesignUnit"/> (UI queue P17; v3.3.0 B).</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public IEnumerable<(ParsedUnit Unit, Entity Entity)> Units => _units.Values.Select(u => (u.Unit, u.Entity));

    /// <summary>Each unit of the hierarchy (the one that counts for its name), in the order first seen.</summary>
    public IEnumerable<DesignUnit> DesignUnits => _units.Values.Select(u => u.Design);

    /// <summary>The unit named <paramref name="name"/> with its default generics, or null.</summary>
    public IrDesign? Find(string name) => _units.TryGetValue(name, out var u) ? u.Unit.IrOf(u.Entity) : null;

    /// <summary>True when some unit of the hierarchy instantiates <paramref name="unit"/>.</summary>
    public bool IsInstantiated(string unit) =>
        (_instantiated ??= _units.Values.SelectMany(u => u.Unit.IrOf(u.Entity).Instances).Select(i => i.Unit)
            .ToHashSet(Names.Comparer)).Contains(unit);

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
        var child = u.Unit.IrOf(Bound(u.Entity, instance));
        var generics = GenericValues(instance, child);
        if (generics.Count == 0) return child;

        string key = Names.Key(u.Entity.Name) + "(" + (instance.Architecture is { } arch ? Names.Key(arch) : null) + ")|"
            + string.Join(";", generics.Select(g => (Key: Names.Key(g.Key), g.Value)).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}={g.Value}"));
        if (_specialized.TryGetValue(key, out var known)) return known;

        var specialized = child;
        var unit = u.Frontend.SpecializeUnit(u.Unit.Load, u.Unit.Source, u.Entity.Name, generics); // in its unit's load (C1)
        string where = $"instance \"{instance.Label}\" (line {instance.SourceLine}) of \"{u.Entity.Name}\" with {string.Join(", ", generics.Select(g => $"{g.Key} => {g.Value}"))}";
        if (unit is { Error: { } error })
            _diagnostics.Add(Warning(null, instance.SourceLine, $"{where}: the specialized unit does not analyse ({error.Message}); it counts with its default generics"));
        else if (unit is not null && u.Frontend.PickTop(unit.Entities, u.Entity.Name) is { } entity)
            specialized = unit.IrOf(Bound(entity, instance));
        _specialized[key] = specialized;
        return specialized;
    }

    /// <summary>
    /// <paramref name="entity"/> with the architecture <paramref name="instance"/> names (<c>entity work.e(arch)</c>, v3.2.7 L7);
    /// its default (the last analysed) when it names none, or names one the entity does not have (a warning says so).
    /// </summary>
    private Entity Bound(Entity entity, IrInstance instance)
    {
        if (instance.Architecture is not { Length: > 0 } name) return entity;
        if (entity.WithArchitecture(name) is { } bound) return bound;
        _diagnostics.Add(Warning(null, instance.SourceLine,
            $"instance \"{instance.Label}\" (line {instance.SourceLine}) names architecture \"{name}\" of \"{entity.Name}\", which has "
            + (entity.ArchitectureNames.Count == 0 ? "none" : $"only {string.Join(", ", entity.ArchitectureNames.Select(n => $"\"{n}\""))}")
            + $": it counts with \"{entity.Architecture?.Name}\" (analyse the file that declares \"{name}\" or fix the name)"));
        return entity;
    }

    /// <summary>The generic map's values (formal → value as written), or none when it does not bind (a diagnostic says why).</summary>
    private Dictionary<string, string> GenericValues(IrInstance instance, IrDesign child)
    {
        var values = new Dictionary<string, string>(Names.Comparer);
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

    /// <summary>
    /// The resources of <paramref name="design"/> with one copy of each instance's subtree. Flip-flops, DSPs and
    /// block RAM add up instance by instance; the LUTs are those of the flat netlist (<see cref="NetlistFlattener"/>,
    /// as yosys maps after <c>flatten</c>), plus the subtree of an instance that could not be inlined (v3.2.7 L5).
    /// </summary>
    public ResourceUsage HierarchicalOf(IrDesign design)
    {
        if (!_hierarchical.TryGetValue(design, out var usage))
        {
            usage = ResourceEstimator.Hierarchical(design, SelfOf, Resolve);
            if (Aggregates(design))
            {
                var (flat, keptLuts) = FlatOf(design);
                usage = usage with { LUTs = ResourceEstimator.LutsOf(flat, _fabric).Total + keptLuts };
            }
            _hierarchical[design] = usage;
        }
        return usage;
    }

    /// <summary>
    /// The netlist of <paramref name="design"/> with its instances inlined, recursively, and the LUTs of the
    /// subtrees it kept as instance cells (a port that does not pair, or a unit already being inlined: a cycle).
    /// </summary>
    private (Netlist Netlist, int KeptLuts) FlatOf(IrDesign design)
    {
        if (_flat.TryGetValue(design, out var known)) return known;
        var netlist = NetlistOf(design);
        if (!_flattening.Add(design)) return (netlist, 0);
        try
        {
            IrDesign? ChildOf(Cell cell) =>
                cell.Attrs?.GetValueOrDefault("Instance") is { } label
                && design.Instances.FirstOrDefault(i => i.Label == label) is { } instance ? Resolve(instance) : null;
            var result = NetlistFlattener.Flatten(netlist,
                cell => ChildOf(cell) is { } child && !_flattening.Contains(child) ? FlatOf(child).Netlist : null);
            var kept = result.Kept.ToHashSet(ReferenceEqualityComparer.Instance);
            int keptLuts = 0;
            foreach (var cell in netlist.Cells.Where(c => c.Kind == CellKind.BLACKBOX_COMPONENT))
            {
                if (ChildOf(cell) is not { } child) continue;
                keptLuts += kept.Contains(cell)
                    ? ResourceEstimator.Hierarchical(child, SelfOf, Resolve).LUTs
                    : FlatOf(child).KeptLuts;
            }
            return _flat[design] = (result.Netlist, keptLuts);
        }
        finally { _flattening.Remove(design); }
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
