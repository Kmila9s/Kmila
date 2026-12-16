using System.Globalization;
using System.Text;

namespace Kmila.Shared.Services.Flow;

/// <summary>The words a Mermaid flow diagram shows, in the reader's language (the viewer passes its translations).</summary>
public sealed record FlowLabels(
    string Process, string SensitiveTo, string If, string Elsif, string EndIf, string Yes, string No,
    string Case, string EndCase, string OthersPath, string When, string ForLoop, string WhileLoop, string Loop)
{
    /// <summary>English labels (tests, tools without translations).</summary>
    public static FlowLabels English { get; } = new("process", "sensitive to", "if", "elsif", "end if", "yes", "no",
        "case", "end case", "others", "when", "for loop", "while loop", "loop");
}

/// <summary>
/// Draws a <see cref="FlowDiagram"/> as a Mermaid flowchart (the Flow tab, v3.2.4 F): one
/// subgraph per unit, decisions as diamonds chained through their "no" edges, switches with one
/// labeled edge per alternative, loops with a back edge.
/// </summary>
public static class MermaidFlowRenderer
{
    /// <summary>The Mermaid source of <paramref name="diagram"/>; empty when it has no units.</summary>
    public static string Render(FlowDiagram diagram, FlowLabels labels)
    {
        if (diagram.Units.Count == 0) return string.Empty;
        var sb = new StringBuilder();
        sb.AppendLine("flowchart TB");
        // A stable visual identity per node category, in either theme.
        sb.AppendLine("  classDef arch fill:#dbeafe,stroke:#3b82f6,color:#1e3a8a;");
        sb.AppendLine("  classDef proc fill:#fef3c7,stroke:#d97706,color:#78350f;");
        sb.AppendLine("  classDef cond fill:#fae8ff,stroke:#a855f7,color:#581c87;");
        sb.AppendLine("  classDef loop fill:#dcfce7,stroke:#16a34a,color:#14532d;");
        sb.AppendLine("  classDef stmt fill:#f1f5f9,stroke:#64748b,color:#0f172a;");
        var w = new Writer(sb, labels);
        foreach (var unit in diagram.Units) w.Unit(unit);
        return sb.ToString();
    }

    private sealed class Writer(StringBuilder sb, FlowLabels labels)
    {
        private int _id;
        private string Next(string prefix) => $"{prefix}{++_id}";

        public void Unit(FlowUnit unit)
        {
            var entityId = Next("e");
            // VHDL keywords (entity / architecture) stay verbatim: they read the same in any locale's textbook.
            sb.AppendLine(CultureInfo.InvariantCulture, $"  subgraph {entityId}[\"{Esc($"entity {unit.Entity}")}\"]");
            sb.AppendLine("    direction TB");
            var archId = Next("a");
            sb.AppendLine(CultureInfo.InvariantCulture, $"    {archId}[\"{Esc($"architecture {unit.Body}")}\"]:::arch");
            foreach (var item in unit.Items)
            {
                switch (item)
                {
                    case FlowProcess process:
                        var procId = Next("p");
                        string label = $"{labels.Process} #{process.Index}" +
                            (process.Sensitivity.Count > 0 ? $"\\n{labels.SensitiveTo}: {string.Join(", ", process.Sensitivity)}" : "");
                        sb.AppendLine(CultureInfo.InvariantCulture, $"    {procId}[\"{Esc(label)}\"]:::proc");
                        sb.AppendLine(CultureInfo.InvariantCulture, $"    {archId} --> {procId}");
                        string prev = procId;
                        foreach (var node in process.Body) prev = Node(prev, node);
                        break;
                    case FlowConcurrent concurrent:
                        var stmtId = Next("c");
                        sb.AppendLine(CultureInfo.InvariantCulture, $"    {stmtId}[\"{Esc(FlowText.Truncate(concurrent.Text))}\"]:::stmt");
                        sb.AppendLine(CultureInfo.InvariantCulture, $"    {archId} --> {stmtId}");
                        break;
                }
            }
            sb.AppendLine("  end");
        }

        /// <summary>Draws <paramref name="node"/> after <paramref name="prev"/>; returns the id of the last node drawn.</summary>
        private string Node(string prev, FlowNode node, string? inLabel = null, bool inDotted = false)
        {
            switch (node)
            {
                case FlowDecision decision:
                {
                    string endId = Next("ifend");
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    {endId}([\"{Esc(labels.EndIf)}\"]):::stmt");
                    if (decision.Branches.Count == 0) { sb.AppendLine(Edge(prev, endId, inLabel, inDotted)); return endId; }
                    string? from = prev;
                    bool fromDiamond = false, sawElse = false, first = true;
                    foreach (var branch in decision.Branches)
                    {
                        if (branch.Condition is null)
                        {
                            sawElse = true;
                            Body(from!, branch.Body, endId, fromDiamond ? labels.No : (first ? inLabel : null), first && inDotted);
                            from = null;
                            break; // else is terminal
                        }
                        string keyword = first ? labels.If : labels.Elsif;
                        string diaLabel = string.IsNullOrWhiteSpace(branch.Condition) ? keyword : $"{keyword} {FlowText.Truncate(branch.Condition.Trim(), 48)}";
                        string diaId = Next("if");
                        sb.AppendLine(CultureInfo.InvariantCulture, $"    {diaId}{{{{\"{Esc(diaLabel)}\"}}}}:::cond");
                        sb.AppendLine(first ? Edge(prev, diaId, inLabel, inDotted) : Edge(from!, diaId, labels.No, false));
                        Body(diaId, branch.Body, endId, labels.Yes, false);
                        from = diaId;
                        fromDiamond = true;
                        first = false;
                    }
                    // No else: the last diamond's "no" outcome is the implicit skip, drawn dotted.
                    if (!sawElse && from != null && fromDiamond) sb.AppendLine(Edge(from, endId, labels.No, true));
                    return endId;
                }
                case FlowSwitch sw:
                {
                    var diamondId = Next("case");
                    string caseLabel = string.IsNullOrWhiteSpace(sw.Selector) ? labels.Case : $"{labels.Case} {FlowText.Truncate(sw.Selector, 48)}";
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    {diamondId}{{{{\"{Esc(caseLabel)}\"}}}}:::cond");
                    sb.AppendLine(Edge(prev, diamondId, inLabel, inDotted));
                    string endId = Next("caseend");
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    {endId}([\"{Esc(labels.EndCase)}\"]):::stmt");
                    foreach (var c in sw.Cases) Body(diamondId, c.Body, endId, c.IsOthers ? labels.OthersPath : c.Label, false);
                    // No `when others`: the implicit fall-through, so the diamond does not read as exhaustive.
                    if (!sw.Cases.Any(c => c.IsOthers)) sb.AppendLine(Edge(diamondId, endId, labels.OthersPath, true));
                    return endId;
                }
                case FlowLoop loop:
                {
                    var loopId = Next("lp");
                    string label = loop.Kind switch { FlowLoopKind.For => labels.ForLoop, FlowLoopKind.While => labels.WhileLoop, _ => labels.Loop };
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    {loopId}[/\"{Esc(label)}\"/]:::loop");
                    sb.AppendLine(Edge(prev, loopId, inLabel, inDotted));
                    string last = loopId;
                    foreach (var inner in loop.Body) last = Node(last, inner);
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    {last} -.-> {loopId}");
                    return loopId;
                }
                case FlowStep step:
                {
                    var stmtId = Next("s");
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    {stmtId}[\"{Esc(FlowText.Truncate(step.Text))}\"]:::stmt");
                    sb.AppendLine(Edge(prev, stmtId, inLabel, inDotted));
                    return stmtId;
                }
                default:
                    throw new InvalidOperationException($"internal: the flow node {node.GetType().Name} has no Mermaid form");
            }
        }

        /// <summary>A branch body from <paramref name="from"/> into <paramref name="endId"/>; its first edge carries <paramref name="firstLabel"/>.</summary>
        private void Body(string from, IReadOnlyList<FlowNode> body, string endId, string? firstLabel, bool dotted)
        {
            if (body.Count == 0) { sb.AppendLine(Edge(from, endId, firstLabel, dotted)); return; }
            string last = from;
            for (int j = 0; j < body.Count; j++)
                last = j == 0 ? Node(from, body[j], firstLabel, dotted) : Node(last, body[j]);
            sb.AppendLine(Edge(last, endId, null, false));
        }
    }

    /// <summary>One edge, optionally labeled and/or dotted (the label quoted so spaces and glyphs stay one token).</summary>
    private static string Edge(string from, string to, string? label, bool dotted)
    {
        var arrow = dotted ? "-.->" : "-->";
        return string.IsNullOrEmpty(label) ? $"    {from} {arrow} {to}" : $"    {from} {arrow}|\"{Esc(label)}\"| {to}";
    }


    /// <summary>
    /// Escapes a label for a double-quoted Mermaid label rendered as native SVG text
    /// (htmlLabels off): only '&amp;' and '"' need entities; everything else stays raw so VHDL
    /// glyphs survive the SVG/PNG export. The trailing ';' of a VHDL line is dropped.
    /// </summary>
    private static string Esc(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace("\r", "").Replace("\n", " ").TrimEnd(';');
        return s.Replace("&", "&amp;").Replace("\"", "&quot;");
    }
}
