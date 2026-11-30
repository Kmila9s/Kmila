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

        var byName = new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in design.Entities) byName.TryAdd(e.Name, e);
        foreach (var entity in design.Entities)
        {
            string key = $"{item}/{entity.Name}";
            Netlist? netlist = null;
            sections[$"{key}/netlist"] = Guard(() => NetlistCanon.Of(netlist = Synthesizer.Synthesize(design.Unit!.IrOf(entity))));
            sections[$"{key}/diag"] = netlist is null ? "" : NetlistCanon.Diagnostics(netlist);
            var self = entity.ResourceUsage;
            Resources? whole = null;
            string res = self is null ? "none\n" : $"self {Format(self)}\n";
            if (entity.Architecture is not null)
                res += Guard(() => $"hier {Format(whole = Resources.ComputeHierarchical(entity, byName))}\n");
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
    public static int FlipFlops(Entity entity, DesignResult design)
    {
        var byName = new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in design.Entities) byName.TryAdd(e.Name, e);
        return Resources.ComputeHierarchical(entity, byName).FlipFlops;
    }

    private static string Format(Resources r) =>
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
