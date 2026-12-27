using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Services.Workbench;

/// <summary>Where a moved panel goes.</summary>
public abstract record WbDrop;

/// <summary>Into a zone: as a tab of its first stack (center) or beside the whole zone (an edge).</summary>
public sealed record WbDropZone(WbZone Zone, WbEdge Edge = WbEdge.Center) : WbDrop;

/// <summary>Next to another panel: as a tab of its stack (center) or in a new stack at one of its edges.</summary>
public sealed record WbDropPanel(string Target, WbEdge Edge) : WbDrop;

/// <summary>Floating over the workbench, in this box (fractions of the workbench).</summary>
public sealed record WbDropFloat(double X, double Y, double W, double H) : WbDrop;

/// <summary>Where a panel is: in a zone's stack, or floating.</summary>
public sealed record WbPlace(WbZone? Zone, WbStack? Stack, WbFloat? Float);

/// <summary>
/// The one place that changes a <see cref="WorkbenchLayout"/> (UI2-A). Every operation works on a
/// copy and returns it normalized, so what is saved never changes under a draft, and a layout is
/// always whole: every registered panel placed once, no empty stack, shares that add up, sizes
/// that leave the canvas its room.
/// </summary>
public static class WorkbenchOps
{
    /// <summary>The narrowest a side column gets, as a fraction of the width.</summary>
    public const double MinSide = 0.12;
    /// <summary>The widest a side column gets.</summary>
    public const double MaxSide = 0.45;
    /// <summary>The most both side columns take together: the canvas keeps the rest.</summary>
    public const double MaxSides = 0.6;
    /// <summary>The lowest the bottom zone gets, as a fraction of the height.</summary>
    public const double MinBottom = 0.12;
    /// <summary>The highest the bottom zone gets.</summary>
    public const double MaxBottom = 0.7;
    /// <summary>The smallest share of a split's child, and of either canvas view.</summary>
    public const double MinShare = 0.15;

    /// <summary>The size range of a zone, as a fraction of the workbench (the bottom by height, the sides by width).</summary>
    public static (double Min, double Max) ZoneLimits(WbZone zone) =>
        zone == WbZone.Bottom ? (MinBottom, MaxBottom) : (MinSide, MaxSide);
    /// <summary>The smallest a floating panel gets, on each side.</summary>
    public const double MinFloat = 0.15;

    private static readonly WbZone[] ZoneOrder = [WbZone.Left, WbZone.Right, WbZone.Bottom];

    /// <summary>The size each zone starts with.</summary>
    public static double DefaultSize(WbZone zone) => zone switch
    {
        WbZone.Left => 0.16,
        WbZone.Right => 0.2,
        _ => 0.32,
    };

    /// <summary>Where <paramref name="panel"/> is, or null when the layout does not hold it.</summary>
    public static WbPlace? Locate(WorkbenchLayout layout, string panel)
    {
        foreach (var (zone, root) in layout.Zones)
            if (Stacks(root).FirstOrDefault(s => s.Panels.Contains(panel)) is { } stack)
                return new WbPlace(zone, stack, null);
        return layout.Floats.FirstOrDefault(f => f.Panel == panel) is { } fl ? new WbPlace(null, null, fl) : null;
    }

    /// <summary>Whether <paramref name="view"/> shows <paramref name="panel"/>: the view has it and does not hide it.</summary>
    public static bool IsShown(WorkbenchLayout layout, EditorView view, string panel, WorkbenchPanelRegistry registry) =>
        IsShown(layout, view, null, panel, registry);

    /// <summary>
    /// Whether the canvas, showing <paramref name="view"/> and <paramref name="beside"/> next to it
    /// (UI2-A6), shows <paramref name="panel"/>. The main view rules the panels it has; a panel only
    /// the second view has (the Visual's palette beside the code) follows what that view hides.
    /// </summary>
    public static bool IsShown(WorkbenchLayout layout, EditorView view, EditorView? beside, string panel, WorkbenchPanelRegistry registry)
    {
        if (registry.Find(panel) is not { } p) return false;
        EditorView? rules = p.In(view) ? view : beside is { } b && b != view && p.In(b) ? b : null;
        return rules is { } r && !(layout.Hidden.TryGetValue(r, out var hidden) && hidden.Contains(panel));
    }

    /// <summary>The view shown beside <paramref name="view"/>, or none (none set, or it is the same view).</summary>
    public static EditorView? BesideOf(WorkbenchLayout layout, EditorView view) =>
        layout.Canvas.Beside is { } b && b != view ? b : null;

    /// <summary>
    /// Whether <paramref name="section"/> is drawn inside its home: the arrangement does not place
    /// it (UI2-A5). Not a section: false.
    /// </summary>
    public static bool IsAtHome(WorkbenchLayout layout, string section, WorkbenchPanelRegistry registry) =>
        registry.Find(section)?.IsSection == true && Locate(layout, section) is null;

    /// <summary>Takes <paramref name="section"/> back into its home (it stops being a panel of its own).</summary>
    public static WorkbenchLayout SendHome(WorkbenchLayout layout, string section, WorkbenchPanelRegistry registry)
    {
        RequireKnown(section, registry);
        if (registry.Find(section)!.Home is null)
            throw new ArgumentException($"The panel '{section}' is not a section of another panel, so it has no home to go back to.", nameof(section));
        if (Locate(layout, section) is null) return layout;
        var l = WorkbenchLayoutJson.Clone(layout);
        Detach(l, section);
        return Normalize(l, registry);
    }

    /// <summary>The stacks of a tree, in reading order.</summary>
    public static IEnumerable<WbStack> Stacks(WbNode node) => node switch
    {
        WbStack s => [s],
        WbSplit sp => sp.Children.SelectMany(Stacks),
        _ => [],
    };

    /// <summary>Moves <paramref name="panel"/> to <paramref name="drop"/>.</summary>
    public static WorkbenchLayout Move(WorkbenchLayout layout, string panel, WbDrop drop, WorkbenchPanelRegistry registry)
    {
        RequireKnown(panel, registry);
        if (drop is WbDropPanel { Target: var target } && target == panel) return layout;
        if (drop is WbDropPanel { Edge: WbEdge.Center } onto
            && Locate(layout, onto.Target)?.Stack is { } same && same.Panels.Contains(panel))
            return layout;

        var l = WorkbenchLayoutJson.Clone(layout);
        Detach(l, panel);
        switch (drop)
        {
            case WbDropZone z:
                if (!l.Zones.TryGetValue(z.Zone, out var root) || !Stacks(root).Any())
                    l.Zones[z.Zone] = Stack(panel);
                else if (z.Edge == WbEdge.Center)
                    Stacks(root).First().Panels.Add(panel);
                else
                    l.Zones[z.Zone] = Beside(root, Stack(panel), z.Edge);
                break;
            case WbDropPanel p:
                RequireKnown(p.Target, registry);
                var at = Locate(l, p.Target)
                    ?? throw new ArgumentException($"The panel '{p.Target}' is not in the layout, so nothing can be placed next to it.", nameof(drop));
                if (at.Stack is null)
                {
                    // Next to a floating panel: the moved panel floats on top of it.
                    var f = at.Float!;
                    l.Floats.Add(new WbFloat { Panel = panel, X = f.X + 0.02, Y = f.Y + 0.02, W = f.W, H = f.H });
                }
                else if (p.Edge == WbEdge.Center)
                    at.Stack.Panels.Insert(at.Stack.Panels.IndexOf(p.Target) + 1, panel);
                else
                    Replace(l, at.Zone!.Value, at.Stack, Beside(at.Stack, Stack(panel), p.Edge));
                break;
            case WbDropFloat fl:
                l.Floats.Add(new WbFloat { Panel = panel, X = fl.X, Y = fl.Y, W = fl.W, H = fl.H });
                break;
            default:
                throw new ArgumentException($"Unknown drop target {drop.GetType().Name}.", nameof(drop));
        }
        return Normalize(l, registry);
    }

    /// <summary>Moves <paramref name="panel"/> to position <paramref name="index"/> of its own stack's tabs.</summary>
    public static WorkbenchLayout Reorder(WorkbenchLayout layout, string panel, int index, WorkbenchPanelRegistry registry)
    {
        var l = WorkbenchLayoutJson.Clone(layout);
        var stack = Locate(l, panel)?.Stack
            ?? throw new ArgumentException($"The panel '{panel}' is not in a stack of the layout (it floats or is missing), so it has no tab to reorder.", nameof(panel));
        stack.Panels.Remove(panel);
        stack.Panels.Insert(Math.Clamp(index, 0, stack.Panels.Count), panel);
        return Normalize(l, registry);
    }

    /// <summary>Shows or hides <paramref name="panel"/> in <paramref name="view"/> (and only there).</summary>
    public static WorkbenchLayout SetShown(WorkbenchLayout layout, EditorView view, string panel, bool shown, WorkbenchPanelRegistry registry)
    {
        RequireKnown(panel, registry);
        var l = WorkbenchLayoutJson.Clone(layout);
        var hidden = l.Hidden.TryGetValue(view, out var h) ? h : l.Hidden[view] = [];
        hidden.Remove(panel);
        if (!shown) hidden.Add(panel);
        return Normalize(l, registry);
    }

    /// <summary>Sets a zone's size (a fraction of the width for the columns, of the height for the bottom).</summary>
    public static WorkbenchLayout SetZoneSize(WorkbenchLayout layout, WbZone zone, double size, WorkbenchPanelRegistry registry)
    {
        var l = WorkbenchLayoutJson.Clone(layout);
        l.Sizes[zone] = size;
        if (zone != WbZone.Bottom)
        {
            // The column being dragged keeps what was asked; the other one gives way.
            var other = zone == WbZone.Left ? WbZone.Right : WbZone.Left;
            var mine = Math.Clamp(size, MinSide, MaxSide);
            l.Sizes[zone] = mine;
            if (l.Sizes.TryGetValue(other, out var o) && mine + o > MaxSides)
                l.Sizes[other] = Math.Max(MinSide, MaxSides - mine);
        }
        return Normalize(l, registry);
    }

    /// <summary>
    /// Sets the shares of the split at <paramref name="path"/> in <paramref name="zone"/> (the
    /// child index at each level from the zone's root; empty for the root itself).
    /// </summary>
    public static WorkbenchLayout SetShares(WorkbenchLayout layout, WbZone zone, IReadOnlyList<int> path, IReadOnlyList<double> shares, WorkbenchPanelRegistry registry)
    {
        var l = WorkbenchLayoutJson.Clone(layout);
        var node = l.Zones.GetValueOrDefault(zone)
            ?? throw new ArgumentException($"The {zone} zone holds no panels, so it has no split to resize.", nameof(zone));
        foreach (var i in path)
            node = node is WbSplit sp && i >= 0 && i < sp.Children.Count
                ? sp.Children[i]
                : throw new ArgumentException($"The path [{string.Join(", ", path)}] does not lead to a split in the {zone} zone (step {i} is out of the tree).", nameof(path));
        if (node is not WbSplit split)
            throw new ArgumentException($"The path [{string.Join(", ", path)}] in the {zone} zone leads to a stack, not a split.", nameof(path));
        if (shares.Count != split.Children.Count)
            throw new ArgumentException($"The split has {split.Children.Count} parts but {shares.Count} shares were given.", nameof(shares));
        split.Sizes = [.. shares];
        return Normalize(l, registry);
    }

    /// <summary>Moves or resizes a floating panel (its box in fractions of the workbench).</summary>
    public static WorkbenchLayout SetFloat(WorkbenchLayout layout, string panel, double x, double y, double w, double h, WorkbenchPanelRegistry registry)
    {
        var l = WorkbenchLayoutJson.Clone(layout);
        var f = l.Floats.FirstOrDefault(f => f.Panel == panel)
            ?? throw new ArgumentException($"The panel '{panel}' does not float, so it has no box to move.", nameof(panel));
        (f.X, f.Y, f.W, f.H) = (x, y, w, h);
        // The one being handled comes to the front.
        l.Floats.Remove(f);
        l.Floats.Add(f);
        return Normalize(l, registry);
    }

    /// <summary>Shows <paramref name="view"/> beside the main view; null closes the second view.</summary>
    public static WorkbenchLayout SetBeside(WorkbenchLayout layout, EditorView? view, WorkbenchPanelRegistry registry)
    {
        var l = WorkbenchLayoutJson.Clone(layout);
        l.Canvas.Beside = view;
        return Normalize(l, registry);
    }

    /// <summary>Sets how the canvas shares its room between the two views.</summary>
    public static WorkbenchLayout SetCanvasSplit(WorkbenchLayout layout, double mainShare, WbAxis axis, WorkbenchPanelRegistry registry)
    {
        var l = WorkbenchLayoutJson.Clone(layout);
        l.Canvas.Split = mainShare;
        l.Canvas.Axis = axis;
        return Normalize(l, registry);
    }

    /// <summary>
    /// Makes <paramref name="layout"/> whole, in place, and returns it: unknown and repeated
    /// panels out, every registered panel in (in its default zone; a section left out stays in its
    /// home), no empty stack or one-child
    /// split, nested splits on the same axis flattened, shares and sizes within their limits,
    /// and every collection in a fixed order (so equal layouts write equal JSON).
    /// </summary>
    public static WorkbenchLayout Normalize(WorkbenchLayout layout, WorkbenchPanelRegistry registry)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var zones = new Dictionary<WbZone, WbNode>();
        foreach (var zone in ZoneOrder)
            if (layout.Zones.GetValueOrDefault(zone) is { } root && Clean(root, seen, registry) is { } clean)
                zones[zone] = clean;

        var floats = new List<WbFloat>();
        foreach (var f in layout.Floats)
        {
            if (f is null || !registry.Knows(f.Panel) || !seen.Add(f.Panel)) continue;
            f.W = Math.Clamp(Finite(f.W, 0.3), MinFloat, 1);
            f.H = Math.Clamp(Finite(f.H, 0.4), MinFloat, 1);
            f.X = Math.Clamp(Finite(f.X, 0.3), 0, 1 - f.W);
            f.Y = Math.Clamp(Finite(f.Y, 0.2), 0, 1 - f.H);
            floats.Add(f);
        }

        foreach (var p in registry.All)
        {
            if (p.IsSection || !seen.Add(p.Id)) continue;
            if (zones.TryGetValue(p.DefaultZone, out var root)) Stacks(root).First().Panels.Add(p.Id);
            else zones[p.DefaultZone] = Stack(p.Id);
        }

        var sizes = new Dictionary<WbZone, double>();
        foreach (var zone in ZoneOrder)
        {
            var s = Finite(layout.Sizes.GetValueOrDefault(zone, DefaultSize(zone)), DefaultSize(zone));
            var (min, max) = ZoneLimits(zone);
            sizes[zone] = Math.Clamp(s, min, max);
        }
        var sides = sizes[WbZone.Left] + sizes[WbZone.Right];
        if (sides > MaxSides)
        {
            sizes[WbZone.Left] *= MaxSides / sides;
            sizes[WbZone.Right] *= MaxSides / sides;
        }

        var hidden = new Dictionary<EditorView, List<string>>();
        foreach (var view in Enum.GetValues<EditorView>())
            if (layout.Hidden.GetValueOrDefault(view) is { } list
                && list.Where(registry.Knows).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList() is { Count: > 0 } kept)
                hidden[view] = kept;

        var canvas = layout.Canvas ?? new WbCanvas();
        if (canvas.Beside is { } b && !Enum.IsDefined(b)) canvas.Beside = null;
        if (!Enum.IsDefined(canvas.Axis)) canvas.Axis = WbAxis.Row;
        canvas.Split = Math.Clamp(Finite(canvas.Split, 0.5), MinShare, 1 - MinShare);

        layout.Version = WorkbenchLayout.CurrentVersion;
        // Zones the missing panels opened were added last: back to the fixed order.
        layout.Zones = ZoneOrder.Where(zones.ContainsKey).ToDictionary(z => z, z => zones[z]);
        layout.Floats = floats;
        layout.Sizes = sizes;
        layout.Hidden = hidden;
        layout.Canvas = canvas;
        return layout;
    }

    private static WbNode? Clean(WbNode node, HashSet<string> seen, WorkbenchPanelRegistry registry)
    {
        switch (node)
        {
            case WbStack s:
                s.Panels = s.Panels.Where(p => p is not null && registry.Knows(p) && seen.Add(p)).ToList();
                return s.Panels.Count > 0 ? s : null;
            case WbSplit sp:
                var given = sp.Sizes.Count == sp.Children.Count && sp.Sizes.All(x => double.IsFinite(x) && x > 0);
                var kids = new List<WbNode>();
                var shares = new List<double>();
                for (var i = 0; i < sp.Children.Count; i++)
                {
                    if (sp.Children[i] is not { } child || Clean(child, seen, registry) is not { } c) continue;
                    var share = given ? sp.Sizes[i] : 1;
                    if (c is WbSplit inner && inner.Axis == sp.Axis)
                    {
                        // Same axis: its children join this split, each with its part of the share.
                        var sum = inner.Sizes.Sum();
                        for (var j = 0; j < inner.Children.Count; j++)
                        {
                            kids.Add(inner.Children[j]);
                            shares.Add(share * inner.Sizes[j] / sum);
                        }
                    }
                    else
                    {
                        kids.Add(c);
                        shares.Add(share);
                    }
                }
                if (kids.Count == 0) return null;
                if (kids.Count == 1) return kids[0];
                sp.Children = kids;
                sp.Sizes = Shares(shares);
                if (!Enum.IsDefined(sp.Axis)) sp.Axis = WbAxis.Row;
                return sp;
            default:
                return null;
        }
    }

    /// <summary>Fractions that add up to 1, none under <see cref="MinShare"/> (as far as the count allows).</summary>
    private static List<double> Shares(List<double> raw)
    {
        var floor = Math.Min(MinShare, 1.0 / raw.Count);
        var sum = raw.Sum();
        var s = raw.Select(x => Math.Max(x / sum, floor)).ToList();
        var total = s.Sum();
        return s.Select(x => Math.Round(x / total, 4)).ToList();
    }

    private static double Finite(double value, double fallback) => double.IsFinite(value) ? value : fallback;

    private static WbStack Stack(string panel) => new() { Panels = [panel] };

    private static WbSplit Beside(WbNode target, WbNode added, WbEdge edge)
    {
        var axis = edge is WbEdge.Start or WbEdge.End ? WbAxis.Row : WbAxis.Column;
        var before = edge is WbEdge.Start or WbEdge.Top;
        return new WbSplit
        {
            Axis = axis,
            Children = before ? [added, target] : [target, added],
            Sizes = [0.5, 0.5],
        };
    }

    private static void Detach(WorkbenchLayout l, string panel)
    {
        foreach (var root in l.Zones.Values)
            foreach (var s in Stacks(root))
                s.Panels.Remove(panel);
        l.Floats.RemoveAll(f => f.Panel == panel);
    }

    private static void Replace(WorkbenchLayout l, WbZone zone, WbNode old, WbNode with)
    {
        if (ReferenceEquals(l.Zones[zone], old)) { l.Zones[zone] = with; return; }
        if (!ReplaceIn(l.Zones[zone], old, with))
            throw new InvalidOperationException($"The {zone} zone lost track of a stack while placing a panel; the layout was left as it was.");
    }

    private static bool ReplaceIn(WbNode node, WbNode old, WbNode with)
    {
        if (node is not WbSplit sp) return false;
        var i = sp.Children.FindIndex(c => ReferenceEquals(c, old));
        if (i >= 0) { sp.Children[i] = with; return true; }
        return sp.Children.Any(c => ReplaceIn(c, old, with));
    }

    private static void RequireKnown(string panel, WorkbenchPanelRegistry registry)
    {
        if (!registry.Knows(panel))
            throw new ArgumentException($"No workbench panel is registered with the id '{panel}'.", nameof(panel));
    }
}
