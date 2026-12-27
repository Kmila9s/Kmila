using System.Globalization;
using Interpreter.Synthesis;
using Kmila.Shared.Services;

namespace Kmila.Shared.Models;

/// <summary>
/// Per-cell colours. Body fills the gate's silhouette; stroke is the outline (and a block card's header);
/// label is the text drawn on the body (operator, title, glyph, port names) and onStroke the text drawn on
/// the stroke (a block card's header). Same colours on screen and in the SVG export so the two views match.
/// </summary>
public sealed record SchematicCellColours(string Body, string Stroke, string Label, string OnStroke);

/// <summary>
/// Bundle of colour assignments produced by the on-screen viewer's
/// random hue sweep. Carried into <c>SchematicExporter</c> when the
/// user picks the Color export mode so the exported diagram uses
/// the same palette they're looking at — including the result of
/// the Shuffle button.
/// </summary>
/// <remarks>
/// Empty maps are allowed and treated as "fall through to the
/// monochrome defaults" — keeps the exporter resilient to a viewer
/// that hasn't generated colours yet (e.g. mid-render or after a
/// hard reload).
/// </remarks>
public sealed class SchematicColourPalette
{
    /// <summary>Colour triple per cell, keyed by cell identifier.</summary>
    public Dictionary<string, SchematicCellColours> Cells { get; init; } = new();
    /// <summary>Colour per port, keyed by port name.</summary>
    public Dictionary<string, string> Ports { get; init; } = new();
    /// <summary>Colour per wire/net, keyed by wire identifier.</summary>
    public Dictionary<string, string> Wires { get; init; } = new();

    /// <summary>
    /// The viewer's palette for <paramref name="netlist"/>: a random hue per gate kind with a lightness sweep
    /// across its instances, a hue per input/output port and one per wire driver (golden angle). Every text
    /// colour is chosen by <see cref="ColorContrast.TextOn(string)"/> against the fill it sits on, so it
    /// reads at ≥ 4.5:1 whatever the hue (UI2-I4). <paramref name="rng"/> fixes the hues: seeded for a
    /// stable view, unseeded for Shuffle.
    /// </summary>
    public static SchematicColourPalette Generate(Netlist netlist, Random rng)
    {
#pragma warning disable CA5394 // Random is non-security here: schematic hue jitter, not cryptographic
        var palette = new SchematicColourPalette();
        foreach (var group in netlist.Cells.GroupBy(c => c.Kind))
        {
            // Random base hue per kind. Saturation kept high so the gate bodies read clearly against the page.
            double baseHue = rng.NextDouble() * 360;
            double sat = 0.55 + rng.NextDouble() * 0.20;
            var cells = group.ToList();
            for (int i = 0; i < cells.Count; i++)
            {
                // Lightness sweep across instances, 0.55..0.78: the floor keeps the darkest shade apart from
                // the dark canvas; the stroke never goes darker than 0.40.
                int n = cells.Count;
                double t = n > 1 ? (double)i / (n - 1) : 0.5;
                double lightness = 0.55 + t * 0.23;
                double strokeL = Math.Max(0.40, lightness - 0.20);
                string body = Hsl(baseHue, sat, lightness), stroke = Hsl(baseHue, sat, strokeL);
                palette.Cells[cells[i].Id] = new SchematicCellColours(body, stroke,
                    Label: ColorContrast.TextOn(body), OnStroke: ColorContrast.TextOn(stroke));
            }
        }

        // Each input/output port gets its own hue so wires leaving different inputs read as different tracks.
        var inputs = netlist.Ports.Where(p => p.Direction is PortDir.In or PortDir.InOut).ToList();
        var outputs = netlist.Ports.Where(p => p.Direction is PortDir.Out or PortDir.Buffer).ToList();
        double inBase = rng.NextDouble() * 360;
        double outBase = (inBase + 180) % 360;
        for (int i = 0; i < inputs.Count; i++)
            palette.Ports[inputs[i].NetId] = Hsl((inBase + i * (360.0 / Math.Max(1, inputs.Count))) % 360, 0.65, 0.62);
        for (int i = 0; i < outputs.Count; i++)
            palette.Ports[outputs[i].NetId] = Hsl((outBase + i * (360.0 / Math.Max(1, outputs.Count))) % 360, 0.65, 0.62);

        // One hue per driver, spaced by the golden angle: a net and its branches share the driver's colour,
        // two drivers are always visibly distinct. Drivers are sorted so the mapping is stable until Shuffle.
        var producerOfNet = new Dictionary<string, string>();
        foreach (var c in netlist.Cells)
            foreach (var pin in c.Outputs)
                producerOfNet[pin.NetId] = c.Id;
        const double goldenAngle = 137.50776405003785;
        double wireStart = rng.NextDouble() * 360;
        var drivers = producerOfNet.Values.Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
        var hueByDriver = new Dictionary<string, double>(drivers.Count);
        for (int i = 0; i < drivers.Count; i++)
            hueByDriver[drivers[i]] = (wireStart + i * goldenAngle) % 360;
        foreach (var (netId, driverId) in producerOfNet)
            palette.Wires[netId] = Hsl(hueByDriver[driverId], 0.68, 0.55);
        return palette;
#pragma warning restore CA5394
    }

    private static string Hsl(double hue, double sat, double lightness)
        => $"hsl({hue.ToString("0", CultureInfo.InvariantCulture)} "
           + $"{(sat * 100).ToString("0", CultureInfo.InvariantCulture)}% "
           + $"{(lightness * 100).ToString("0", CultureInfo.InvariantCulture)}%)";
}
