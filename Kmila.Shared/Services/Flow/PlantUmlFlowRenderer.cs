using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Kmila.Shared.Services.Flow;

/// <summary>
/// Draws a <see cref="FlowDiagram"/> as a PlantUML activity diagram (<c>.puml</c>, for PlantUML
/// tooling: VS Code, IntelliJ, plantuml.jar, kroki). The format is the one Kmila exported before
/// v3.2.4 (title, skinparams, one partition per unit, <c>fork</c> for concurrent items).
/// </summary>
public static class PlantUmlFlowRenderer
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The PlantUML source of <paramref name="diagram"/>; empty when it has no units.</summary>
    public static string Render(FlowDiagram diagram)
    {
        if (diagram.Units.Count == 0) return string.Empty;
        var sb = new StringBuilder();
        sb.AppendLine("@startuml");
        sb.AppendLine("title Kmila — Control flow");
        sb.AppendLine("skinparam shadowing false");
        sb.AppendLine("skinparam activity {");
        sb.AppendLine("  BackgroundColor #f1f5f9");
        sb.AppendLine("  BorderColor #64748b");
        sb.AppendLine("  DiamondBackgroundColor #fae8ff");
        sb.AppendLine("  DiamondBorderColor #a855f7");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("start");
        foreach (var unit in diagram.Units) Unit(sb, unit);
        sb.AppendLine("stop");
        sb.AppendLine("@enduml");
        return sb.ToString();
    }

    private static void Unit(StringBuilder sb, FlowUnit unit)
    {
        sb.AppendLine(Inv, $"partition \"entity {EscapeQuoted(unit.Entity)} / architecture {EscapeQuoted(unit.Body)}\" {{");
        if (unit.Items.Count > 1)
        {
            sb.AppendLine("  fork");
            for (int i = 0; i < unit.Items.Count; i++)
            {
                if (i > 0) sb.AppendLine("  fork again");
                Item(sb, unit.Items[i], 2);
            }
            sb.AppendLine("  end fork");
        }
        else if (unit.Items.Count == 1)
        {
            Item(sb, unit.Items[0], 1);
        }
        sb.AppendLine("}");
    }

    private static void Item(StringBuilder sb, FlowItem item, int indent)
    {
        var pad = Pad(indent);
        switch (item)
        {
            case FlowProcess process:
                string label = $"process #{process.Index}" +
                    (process.Sensitivity.Count > 0 ? $" (sensitive to: {string.Join(", ", process.Sensitivity)})" : "");
                sb.AppendLine(Inv, $"{pad}partition \"{EscapeQuoted(label)}\" {{");
                foreach (var node in process.Body) Node(sb, node, indent + 1);
                sb.AppendLine(Inv, $"{pad}}}");
                break;
            case FlowConcurrent concurrent:
                sb.AppendLine(Inv, $"{pad}:{EscapeLabel(Truncate(concurrent.Text))};");
                break;
        }
    }

    private static void Node(StringBuilder sb, FlowNode node, int indent)
    {
        var pad = Pad(indent);
        switch (node)
        {
            case FlowDecision decision:
                bool first = true, hasElse = false;
                foreach (var branch in decision.Branches)
                {
                    if (branch.Condition is null)
                    {
                        hasElse = true;
                        sb.AppendLine(Inv, $"{pad}else (no)");
                    }
                    else
                    {
                        string condition = string.IsNullOrWhiteSpace(branch.Condition) ? "?" : Truncate(branch.Condition.Trim(), 48);
                        sb.AppendLine(Inv, $"{pad}{(first ? "if" : "elseif")} (\"{EscapeQuoted(condition)}\") then (yes)");
                    }
                    first = false;
                    foreach (var inner in branch.Body) Node(sb, inner, indent + 1);
                }
                if (decision.Branches.Count == 0) { sb.AppendLine(Inv, $"{pad}:if (empty);"); return; }
                if (!hasElse) sb.AppendLine(Inv, $"{pad}else (no)");
                sb.AppendLine(Inv, $"{pad}endif");
                break;
            case FlowSwitch sw:
                sb.AppendLine(Inv, $"{pad}switch (\"{EscapeQuoted(Truncate(sw.Selector, 48))}\")");
                foreach (var c in sw.Cases)
                {
                    sb.AppendLine(Inv, $"{pad}case (\"{EscapeQuoted(Truncate(c.Label, 32))}\")");
                    foreach (var inner in c.Body) Node(sb, inner, indent + 1);
                }
                sb.AppendLine(Inv, $"{pad}endswitch");
                break;
            case FlowLoop loop:
                string keyword = loop.Kind switch { FlowLoopKind.For => "for", FlowLoopKind.While => "while", _ => "loop" };
                sb.AppendLine(Inv, $"{pad}repeat :{EscapeLabel(keyword)};");
                foreach (var inner in loop.Body) Node(sb, inner, indent + 1);
                sb.AppendLine(Inv, $"{pad}repeat while (\"{EscapeQuoted(keyword)} iter\")");
                break;
            case FlowStep step:
                sb.AppendLine(Inv, $"{pad}:{EscapeLabel(Truncate(step.Text))};");
                break;
        }
    }

    /// <summary>Collapses whitespace and cuts <paramref name="s"/> to <paramref name="max"/> characters with an ellipsis.</summary>
    internal static string Truncate(string s, int max = 64)
    {
        if (string.IsNullOrEmpty(s)) return s;
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s.Length <= max ? s : s[..(max - 1)] + "…";
    }

    /// <summary>
    /// Escapes a label of the <c>:label;</c> action syntax: PlantUML ends it at <c>;</c>, so the
    /// trailing <c>;</c> of a VHDL line is dropped and inner ones become <c>,</c>; line breaks become spaces.
    /// </summary>
    private static string EscapeLabel(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        s = s.Replace("\r", "", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).TrimEnd(';').Trim();
        return s.Replace(";", ",", StringComparison.Ordinal);
    }

    /// <summary>Escapes text for a double-quoted PlantUML token: only quotes (and line breaks) need care.</summary>
    private static string EscapeQuoted(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s.Replace("\r", "", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).Replace("\"", "'", StringComparison.Ordinal).Trim();
    }

    private static string Pad(int indent) => indent <= 0 ? string.Empty : new string(' ', indent * 2);
}
