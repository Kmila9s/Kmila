using System.Globalization;
using System.Text;
using Interpreter.Synthesis;

namespace Kmila.TestKit.Shape;

/// <summary>
/// A netlist as text that does not depend on how the synthesizer numbered or ordered what
/// it emitted (v3.2.4 characterisation): a named net is its name, a constant its value and an
/// internal net the structure of the cell that drives it; the cells are listed sorted. Two
/// netlists with the same circuit read the same; a different circuit reads differently.
/// </summary>
public static partial class NetlistCanon
{
    /// <summary>
    /// The canonical text of <paramref name="netlist"/> (ports, cells, source-line groups). A GUID
    /// the synthesizer put in a name (the conditional assignment's <c>_expr_&lt;guid&gt;</c>, bug S7,
    /// fixed by v3.2.4 G) reads as <c>&lt;guid&gt;</c>, so that the text is the same on every run.
    /// </summary>
    public static string Of(Netlist netlist) => WithoutGuids(Text(netlist));

    /// <summary><paramref name="text"/> with every 32-digit GUID replaced by <c>&lt;guid&gt;</c>.</summary>
    public static string WithoutGuids(string text) => Guid32().Replace(text, "<guid>");

    [System.Text.RegularExpressions.GeneratedRegex("[0-9a-f]{32}")]
    private static partial System.Text.RegularExpressions.Regex Guid32();

    private static string Text(Netlist netlist)
    {
        var keys = new Keys(netlist);
        var sb = new StringBuilder();
        sb.Append("[ports]\n");
        foreach (var p in netlist.Ports)
            sb.Append(CultureInfo.InvariantCulture, $"{p.Name} {p.Direction} {p.Width} {keys.Of(p.NetId)}\n");

        var cells = netlist.Cells.Select(keys.Cell).OrderBy(l => l, StringComparer.Ordinal).ToList();
        sb.Append(CultureInfo.InvariantCulture, $"[cells] {cells.Count}\n");
        foreach (var c in cells) sb.Append(c).Append('\n');

        sb.Append("[groups]\n");
        foreach (var g in netlist.Cells.Select(c => c.SourceLine).Concat(netlist.Nets.Select(n => n.SourceLine))
                     .Where(s => !string.IsNullOrEmpty(s)).Select(s => WithoutGuids(s!)).Distinct().OrderBy(s => s, StringComparer.Ordinal))
            sb.Append(g).Append('\n');
        return sb.ToString();
    }

    /// <summary>The diagnostics of <paramref name="netlist"/>, sorted.</summary>
    public static string Diagnostics(Netlist netlist) =>
        WithoutGuids(string.Concat(netlist.Diagnostics
            .Select(d => $"{d.Severity} {d.Kind}: {d.Message}{(d.SourceLine is null ? "" : " @" + d.SourceLine)}\n")
            .OrderBy(l => l, StringComparer.Ordinal)));

    /// <summary>Cells per kind (<c>AND:3,DFF:2</c>), the bits of its registers and its black boxes.</summary>
    public static (string Cells, int DffBits, int BlackBoxes) Summary(Netlist netlist)
    {
        var widths = netlist.Nets.ToDictionary(n => n.Id, n => n.Width, StringComparer.Ordinal);
        string cells = string.Join(",", netlist.Cells.GroupBy(c => c.Kind).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal)
            .Select(g => $"{g.Key}:{g.Count()}"));
        int dffBits = netlist.Cells.Where(c => c.Kind == CellKind.DFF)
            .Sum(c => c.Outputs.Sum(o => o.BusBit is null ? widths.GetValueOrDefault(o.NetId, 1) : 1));
        int blackBoxes = netlist.Cells.Count(c => c.Kind is CellKind.BLACKBOX_PROCESS or CellKind.BLACKBOX_COMPONENT);
        return (cells, dffBits, blackBoxes);
    }

    /// <summary>The canonical key of each net: by name, by value, or by the structure that drives it.</summary>
    private sealed class Keys(Netlist netlist)
    {
        private readonly Dictionary<string, Net> _nets = netlist.Nets.ToDictionary(n => n.Id, StringComparer.Ordinal);
        private readonly Dictionary<string, (Cell Cell, string Pin)> _driver = Drivers(netlist);
        private readonly Dictionary<string, string> _memo = new(StringComparer.Ordinal);
        private readonly HashSet<string> _open = new(StringComparer.Ordinal);

        private static Dictionary<string, (Cell, string)> Drivers(Netlist netlist)
        {
            var map = new Dictionary<string, (Cell, string)>(StringComparer.Ordinal);
            foreach (var c in netlist.Cells)
                foreach (var o in c.Outputs)
                    map.TryAdd(o.NetId, (c, o.Name));
            return map;
        }

        public string Of(string netId)
        {
            if (_memo.TryGetValue(netId, out var known)) return known;
            if (!_nets.TryGetValue(netId, out var net)) return "?" + netId;
            if (net.ConstValue is not null) return _memo[netId] = $"#{net.ConstValue}/{net.Width}";
            if (net.Origin != NetOrigin.Internal) return _memo[netId] = $"@{WithoutGuids(net.Name)}/{net.Width}";
            if (!_driver.TryGetValue(netId, out var d)) return _memo[netId] = $"~undriven/{net.Width}";
            if (!_open.Add(netId)) return "^loop";
            // A fixed-size digest of the driving structure: the full text would grow with every
            // reconvergent path (an adder's carry chain doubles it at each bit).
            string key = $"%{Short(Body(d.Cell) + "." + d.Pin)}/{net.Width}";
            _open.Remove(netId);
            return _memo[netId] = key;
        }

        private static string Short(string text) =>
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];

        /// <summary>A cell by its kind, attributes and inputs (its outputs are what it drives).</summary>
        private string Body(Cell c)
        {
            var attrs = c.Attrs is null ? "" : "{" + string.Join(";", c.Attrs.OrderBy(a => a.Key, StringComparer.Ordinal)
                .Select(a => $"{a.Key}={a.Value}")) + "}";
            var inputs = string.Join(",", c.Inputs.Select(p => $"{p.Name}={Of(p.NetId)}{(p.BusBit is { } b ? "[" + b + "]" : "")}"));
            return $"{c.Kind}{attrs}({inputs})";
        }

        public string Cell(Cell c) =>
            $"{Body(c)} -> ({string.Join(",", c.Outputs.Select(p => $"{p.Name}={Of(p.NetId)}{(p.BusBit is { } b ? "[" + b + "]" : "")}"))})";
    }
}
