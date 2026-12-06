using System.Text.Json.Serialization;
using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Services.Workbench;

/// <summary>The three zones around the editor's canvas (UI2-A).</summary>
public enum WbZone
{
    /// <summary>The column at the start of the canvas (left in left-to-right languages).</summary>
    Left,
    /// <summary>The column at the end of the canvas.</summary>
    Right,
    /// <summary>The band under the canvas and both columns.</summary>
    Bottom,
}

/// <summary>How a split lays out its children.</summary>
public enum WbAxis
{
    /// <summary>Side by side.</summary>
    Row,
    /// <summary>One above the other.</summary>
    Column,
}

/// <summary>Where a dragged panel lands relative to its target.</summary>
public enum WbEdge
{
    /// <summary>As a new tab of the target's stack.</summary>
    Center,
    /// <summary>In a new stack before the target, side by side.</summary>
    Start,
    /// <summary>In a new stack after the target, side by side.</summary>
    End,
    /// <summary>In a new stack above the target.</summary>
    Top,
    /// <summary>In a new stack below the target.</summary>
    Bottom,
}

/// <summary>A node of a zone's tree: a stack of panels or a split of nodes.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(WbStack), "stack")]
[JsonDerivedType(typeof(WbSplit), "split")]
public abstract class WbNode
{
}

/// <summary>Panels shown as tabs in one place; the first one the view has is shown until another is picked.</summary>
public sealed class WbStack : WbNode
{
    /// <summary>The panel ids, in tab order.</summary>
    public List<string> Panels { get; set; } = [];
}

/// <summary>Nodes laid out along an axis, each with its share of the space.</summary>
public sealed class WbSplit : WbNode
{
    /// <summary>Side by side or one above the other.</summary>
    public WbAxis Axis { get; set; }

    /// <summary>The nodes, in order.</summary>
    public List<WbNode> Children { get; set; } = [];

    /// <summary>Each child's share (fractions that add up to 1), in the same order.</summary>
    public List<double> Sizes { get; set; } = [];
}

/// <summary>A panel floating over the workbench; its box is in fractions of the workbench.</summary>
public sealed class WbFloat
{
    /// <summary>The floating panel.</summary>
    public string Panel { get; set; } = "";

    /// <summary>Distance from the start edge, as a fraction of the width.</summary>
    public double X { get; set; }

    /// <summary>Distance from the top, as a fraction of the height.</summary>
    public double Y { get; set; }

    /// <summary>Width, as a fraction of the workbench's width.</summary>
    public double W { get; set; }

    /// <summary>Height, as a fraction of the workbench's height.</summary>
    public double H { get; set; }
}

/// <summary>
/// The canvas: the view the top bar picks, and optionally a second view beside it (UI2-A6).
/// Only the second view is part of the arrangement; the first is where the user navigates.
/// </summary>
public sealed class WbCanvas
{
    /// <summary>The view shown beside the main one, or none.</summary>
    public EditorView? Beside { get; set; }

    /// <summary>Side by side or one above the other.</summary>
    public WbAxis Axis { get; set; } = WbAxis.Row;

    /// <summary>The main view's share of the canvas.</summary>
    public double Split { get; set; } = 0.5;
}

/// <summary>
/// The arrangement of the editor's workbench in Advanced (UI2-A): which panels each zone holds
/// and how, the zones' sizes, the floating panels, the canvas, and which panels each view hides.
/// It holds only what «Guardar acomodo» saves; the open tab of each stack, the maximized panel
/// and the folded bottom are the session's (<see cref="WorkbenchState"/>). Change it only
/// through <see cref="WorkbenchOps"/>, which keeps it whole.
/// </summary>
public sealed class WorkbenchLayout
{
    /// <summary>The format this build writes.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The format of this layout.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Each zone's tree; a zone without panels has no entry.</summary>
    public Dictionary<WbZone, WbNode> Zones { get; set; } = [];

    /// <summary>Each zone's size: the columns as a fraction of the width, the bottom of the height.</summary>
    public Dictionary<WbZone, double> Sizes { get; set; } = [];

    /// <summary>The floating panels, back to front.</summary>
    public List<WbFloat> Floats { get; set; } = [];

    /// <summary>The canvas's arrangement.</summary>
    public WbCanvas Canvas { get; set; } = new();

    /// <summary>The panels each view hides (what is seen is per view; where it is, global).</summary>
    public Dictionary<EditorView, List<string>> Hidden { get; set; } = [];
}
