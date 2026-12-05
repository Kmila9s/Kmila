using System.Globalization;
using System.Text;
using Interpreter.Services;
using Interpreter.Synthesis;
using Kmila.Frontend;
using Kmila.Shared.Services.Flow;

namespace Kmila.TestKit.Shape;

/// <summary>
/// What a design looks like outside simulation — its synthesized netlist, the diagnostics of
/// the synthesis, its resource estimate and its control-flow diagram — as canonical text
/// sections, one per entity (v3.2.4 characterisation: <c>SimulatorBench shape</c>). A change
/// to synthesis, resources or flow shows as a different section; each one is explained.
/// </summary>
public static class DesignShape
{
    /// <summary>One entity's sections and its summary row.</summary>
    /// <param name="Sections">Section key (<c>&lt;item&gt;/&lt;entity&gt;/netlist|diag|res</c>, <c>&lt;item&gt;/flow</c>) → text.</param>
    /// <param name="Summary">Tab-separated summary rows, one per entity (see <see cref="SummaryHeader"/>).</param>
    public sealed record Shape(IReadOnlyDictionary<string, string> Sections, IReadOnlyList<string> Summary);

    /// <summary>The columns of a summary row.</summary>
    public const string SummaryHeader = "key\tcells\tdffBits\tblackBoxes\twarnings\tFF\tLUT\tDSP\tBRAM\tIO\tCLK\tflowLines";

    /// <summary>The shape of every entity of <paramref name="design"/>, under the key prefix <paramref name="item"/>.</summary>
    public static Shape Of(string item, DesignResult design)
    {
        var sections = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var summary = new List<string>();
        string flow = Guard(() => PlantUmlFlowRenderer.Render(FlowModelBuilder.Build(design.Entities.Select(design.Unit!.IrOf))));
        sections[$"{item}/flow"] = flow;
        int flowLines = flow.Count(ch => ch == '\n');

        var hierarchy = DesignHierarchy.Of(Frontends.For(design.Language), design.Unit!);
        foreach (var entity in design.Entities)
        {
            string key = $"{item}/{entity.Name}";
            Netlist? netlist = null;
            var ir = design.Unit!.IrOf(entity);
            sections[$"{key}/netlist"] = Guard(() => NetlistCanon.Of(netlist = hierarchy.NetlistOf(ir)));
            sections[$"{key}/diag"] = netlist is null ? "" : NetlistCanon.Diagnostics(netlist);
            ResourceUsage? self = null, whole = null;
            string res = "none\n";
            if (ir.HasBody)
            {
                res = Guard(() => $"self {Format(self = hierarchy.SelfOf(ir))}\n");
                res += Guard(() => $"hier {Format(whole = hierarchy.HierarchicalOf(ir))}\n");
            }
            sections[$"{key}/res"] = res;

            var (cells, dffBits, blackBoxes) = netlist is null ? ("error", 0, 0) : NetlistCanon.Summary(netlist);
            int warnings = netlist?.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning) ?? 0;
            var r = whole ?? self;
            summary.Add(string.Join('\t', key, cells, dffBits, blackBoxes, warnings,
                r?.FlipFlops ?? 0, r?.LUTs ?? 0, r?.DSPSlices ?? 0,
                (r?.BRAMBlocks ?? 0).ToString("0.##", CultureInfo.InvariantCulture), r?.IOPins ?? 0, r?.ClockDomains ?? 0, flowLines));
        }
        return new Shape(sections, summary);
    }

    /// <summary>
    /// Kmila's register bits for <paramref name="entity"/> with everything it instantiates
    /// (what <c>ghdl synth</c> counts for the same top): the oracle side of <c>ffcheck</c>.
    /// </summary>
    public static int FlipFlops(Entity entity, DesignResult design) => Hierarchical(entity, design).FlipFlops;

    /// <summary>
    /// Kmila's 4-input LUTs for <paramref name="entity"/> with everything it instantiates (what yosys
    /// maps for the same top, <c>SB_LUT4</c>): the Kmila side of <c>lutcheck</c> (v3.2.5 G).
    /// </summary>
    public static int Luts(Entity entity, DesignResult design) => Hierarchical(entity, design).LUTs;

    private static ResourceUsage Hierarchical(Entity entity, DesignResult design)
    {
        var ir = design.Unit!.IrOf(entity);
        var hierarchy = Hierarchies.GetValue(design, d => DesignHierarchy.Of(Frontends.For(d.Language), d.Unit!));
        return hierarchy.HierarchicalOf(ir);
    }

    // One hierarchy per loaded design: the entities of a file share their children's syntheses.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DesignResult, DesignHierarchy> Hierarchies = new();

    private static string Format(ResourceUsage r) =>
        string.Create(CultureInfo.InvariantCulture,
            $"FF={r.FlipFlops} LUT={r.LUTs} DSP={r.DSPSlices} BRAM={r.BRAMBlocks:0.##} IO={r.IOPins} CLK={r.ClockDomains} clocks=[{string.Join(",", r.ClockSignals.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))}]");

    /// <summary>The text <paramref name="make"/> produces, or the error it raised (a shape, not a crash).</summary>
    private static string Guard(Func<string> make)
    {
        try { return make(); }
        catch (Exception e) { return $"error: {e.GetType().Name}: {FirstLine(e.Message)}\n"; }
    }

    private static string FirstLine(string text) => text.Split('\n')[0].Trim();
}
