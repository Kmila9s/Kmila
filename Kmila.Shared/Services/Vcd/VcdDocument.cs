namespace Kmila.Shared.Services.Vcd;

/// <summary>
/// A parsed VCD dump (Kmila's own or a reference simulator's): signals in
/// declaration order, their value changes in femtoseconds, and a by-name index
/// that resolves the leaf name to the shallowest declaration. Produced by
/// <see cref="VcdReader"/>; compared by <see cref="WaveformComparer"/>.
/// </summary>
public sealed class VcdDocument
{
    /// <summary>An empty document whose names compare by <paramref name="names"/> (G45).</summary>
    public VcdDocument(Interpreter.Ir.IrNames names)
    {
        Names = names;
        ByName = new(names.Comparer);
        ByPath = new(names.Comparer);
    }

    /// <summary>How the names of the dumped design compare (G45): the language's rule, given by the reader's caller.</summary>
    public Interpreter.Ir.IrNames Names { get; }

    /// <summary>Femtoseconds per VCD time unit (from <c>$timescale</c>; 1 ps when absent).</summary>
    public long TimescaleFs { get; internal set; } = Interpreter.Ir.IrTime.FsPerPs;

    /// <summary>Outermost scope of the first declared variable (the design or testbench), or empty.</summary>
    public string Module { get; internal set; } = "";

    /// <summary>One entry per VCD identifier, in declaration order.</summary>
    public List<VcdSignal> Signals { get; } = new();

    /// <summary>
    /// Every <c>$var</c> of the header in order, with the scopes it sits in (v3.3.2 B): also a second declaration of one
    /// identifier (a port aliased to its actual), which <see cref="Signals"/> keeps once.
    /// </summary>
    public List<VcdDeclaration> Declarations { get; } = new();

    /// <summary>Every <c>$scope</c> of the header in order, as its path from the outermost (also an empty one).</summary>
    public List<IReadOnlyList<string>> Scopes { get; } = new();

    /// <summary>
    /// Signal by leaf name (hierarchy and subscript removed), compared by <see cref="Names"/>.
    /// The shallowest declaration wins (a testbench port over a same-named net
    /// inside an instance); among equally deep ones the last declared wins.
    /// </summary>
    public Dictionary<string, VcdSignal> ByName { get; }

    /// <summary>
    /// Signal by path below <see cref="Module"/> (v3.3.2 C): its scopes and its leaf name, joined by dots (<c>a0.f2.s</c>,
    /// <c>g(0).t</c>, <c>cout</c> for one of the module's own), compared by <see cref="Names"/>. Every declaration has its
    /// path, also a second one of an identifier (an <c>inout</c> formal that is its actual).
    /// </summary>
    public Dictionary<string, VcdSignal> ByPath { get; }

    /// <summary>The signal <paramref name="name"/> names: by path (<see cref="ByPath"/>), else by leaf name (<see cref="ByName"/>, its shallowest declaration); null when none.</summary>
    public VcdSignal? Find(string name) =>
        ByPath.TryGetValue(name, out var signal) || ByName.TryGetValue(name, out signal) ? signal : null;

    /// <summary>True when a variable is declared in a scope inside <see cref="Module"/> (a dump of a hierarchy, not a flat one).</summary>
    public bool HasScopes => Declarations.Any(d => d.Scope.Count > 1);

    /// <summary>
    /// Every variable's path below <see cref="Module"/> (<see cref="ByPath"/>), in declaration order: the whole hierarchy the
    /// dump holds, what the bench compares against the reference (v3.3.2 D).
    /// </summary>
    public IReadOnlyList<string> Paths => _paths;

    private readonly List<string> _paths = [];

    /// <summary>Adds <paramref name="signal"/> under <paramref name="path"/> unless that path is already taken (its first declaration wins).</summary>
    internal void AddPath(string path, VcdSignal signal)
    {
        if (ByPath.TryAdd(path, signal)) _paths.Add(path);
    }

    /// <summary>
    /// Leaf names declared in the outermost scope (the testbench's own signals,
    /// not the nets inside its instances), in declaration order.
    /// </summary>
    public IReadOnlyList<string> TopLevelNames
    {
        get
        {
            if (Signals.Count == 0) return [];
            int top = Signals.Min(s => s.Depth);
            return Signals.Where(s => s.Depth == top).Select(s => s.Name).Distinct(Names.Comparer).ToList();
        }
    }
}

/// <summary>One VCD variable: its names, width and time-ordered value changes.</summary>
public sealed class VcdSignal
{
    /// <summary>VCD identifier code.</summary>
    public required string Id { get; init; }

    /// <summary>Leaf name without hierarchy or subscript (<c>/tb/dut/y[3:0]</c> → <c>y</c>).</summary>
    public required string Name { get; init; }

    /// <summary>Leaf name as declared, including any subscript or range token (<c>y[3:0]</c>).</summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// Its path below the module (v3.3.2 C, <see cref="VcdDocument.ByPath"/>), from its first declaration: <c>a0.f2.s</c>; its
    /// leaf name for one of the module's own.
    /// </summary>
    public string Path { get; internal set; } = "";

    /// <summary>Its path with the leaf as declared (<see cref="DisplayName"/>): <c>a0.c[3:0]</c>; what a viewer shows.</summary>
    public string DisplayPath { get; internal set; } = "";

    /// <summary>Scope depth of its shallowest declaration (1 = the outermost module).</summary>
    public int Depth { get; internal set; }

    /// <summary>Bit width (1 for a scalar).</summary>
    public int Width { get; init; } = 1;

    /// <summary>Value changes as written (scalar character or vector bits without the <c>b</c>), ascending in time.</summary>
    public List<VcdChange> Transitions { get; } = new();
}

/// <summary>One <c>$var</c> of a VCD header (<see cref="VcdDocument.Declarations"/>).</summary>
/// <param name="Scope">The scopes it sits in, from the outermost.</param>
/// <param name="Type">The variable type as written (<c>reg</c>, <c>wire</c>, <c>integer</c>, <c>real</c>…).</param>
/// <param name="Width">Its width.</param>
/// <param name="Id">Its identifier code.</param>
/// <param name="Name">Its name as written, with a range when the header gives one (<c>s[3:0]</c>).</param>
public sealed record VcdDeclaration(IReadOnlyList<string> Scope, string Type, int Width, string Id, string Name);

/// <summary>A value change at an absolute time in femtoseconds.</summary>
public readonly record struct VcdChange(long TimeFs, string Value);
