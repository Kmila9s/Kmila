using System.Globalization;
using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Services.Workbench;

/// <summary>
/// A length of the workbench: a percentage of its size, plus a number of stack headers
/// (<c>var(--wb-head)</c>), plus some of each zone's size (<c>var(--wb-left)</c>,
/// <c>var(--wb-right)</c>, <c>var(--wb-bottom)</c>, which the workbench sets with the arrangement's
/// fraction and a floor in rem), plus some of the gutter a divider sits in (<c>var(--wb-gap)</c>).
/// Linear, so a part of a zone is exact without a pixel (rule 29).
/// </summary>
public readonly record struct WbLen(double Pct, double Heads = 0, double Left = 0, double Right = 0, double Bottom = 0, double Gaps = 0)
{
    /// <summary>The length as a CSS value.</summary>
    public string Css
    {
        get
        {
            if (Heads == 0 && Left == 0 && Right == 0 && Bottom == 0 && Gaps == 0) return F(Pct) + "%";
            var terms = new List<string>();
            if (Pct != 0) terms.Add(F(Pct) + "%");
            Add(Heads, "--wb-head");
            Add(Left, "--wb-left");
            Add(Right, "--wb-right");
            Add(Bottom, "--wb-bottom");
            Add(Gaps, "--wb-gap");
            return $"calc({string.Join(" + ", terms)})";

            void Add(double k, string name)
            {
                if (k != 0) terms.Add($"{F(k)} * var({name})");
            }
        }
    }

    /// <summary>The whole length (100 %).</summary>
    public static WbLen Full => new(100);

    /// <summary>The size of <paramref name="zone"/>.</summary>
    public static WbLen Of(WbZone zone) => zone switch
    {
        WbZone.Left => new(0, Left: 1),
        WbZone.Right => new(0, Right: 1),
        _ => new(0, Bottom: 1),
    };

    public static WbLen operator +(WbLen a, WbLen b) =>
        new(a.Pct + b.Pct, a.Heads + b.Heads, a.Left + b.Left, a.Right + b.Right, a.Bottom + b.Bottom, a.Gaps + b.Gaps);
    public static WbLen operator -(WbLen a, WbLen b) => a + b * -1;
    public static WbLen operator *(WbLen a, double k) =>
        new(a.Pct * k, a.Heads * k, a.Left * k, a.Right * k, a.Bottom * k, a.Gaps * k);

    /// <summary>Half the gutter a divider sits in: what each side of the divider gives up.</summary>
    public static WbLen HalfGap => new(0, Gaps: 0.5);

    private static string F(double v) => Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);
}

/// <summary>A box of the workbench, from its start edge and top (logical: it mirrors in right-to-left).</summary>
public readonly record struct WbRect(WbLen X, WbLen Y, WbLen W, WbLen H)
{
    /// <summary>The whole workbench.</summary>
    public static WbRect Whole => new(new(0), new(0), new(100), new(100));

    /// <summary>The box as inline CSS for an absolutely placed element.</summary>
    public string Style => $"inset-inline-start:{X.Css};inset-block-start:{Y.Css};inline-size:{W.Css};block-size:{H.Css}";

    /// <summary>The first header-high strip of the box.</summary>
    public WbRect Head => this with { H = new(0, 1) };

    /// <summary>The box less half a gutter on each side that has a divider (<paramref name="g"/>).</summary>
    public WbRect Inset(WbGaps g)
    {
        var h = WbLen.HalfGap;
        var x = g.Start ? X + h : X;
        var w = W - (g.Start ? h : new(0)) - (g.End ? h : new(0));
        var y = g.Top ? Y + h : Y;
        var hh = H - (g.Top ? h : new(0)) - (g.Bottom ? h : new(0));
        return new WbRect(x, y, w, hh);
    }

    /// <summary>The box under its header.</summary>
    public WbRect Body => this with { Y = Y + new WbLen(0, 1), H = H - new WbLen(0, 1) };
}

/// <summary>The sides of a box that face a divider (and so leave half its gutter).</summary>
public readonly record struct WbGaps(bool Start = false, bool End = false, bool Top = false, bool Bottom = false);

/// <summary>A stack on show: its box, its panels on show (in tab order) and the one that is open.</summary>
public sealed record WbStackBox(WbRect Box, IReadOnlyList<string> Panels, string Active, WbZone? Zone, bool Floating, bool Folded)
{
    /// <summary>A key that stays the same while the stack holds the same first panel.</summary>
    public string Key => (Floating ? "f:" : "s:") + Panels[0];
}

/// <summary>What a divider resizes.</summary>
public enum WbDividerKind
{
    /// <summary>A zone's size (between a zone and the canvas).</summary>
    Zone,
    /// <summary>The shares of two neighbouring parts of a split.</summary>
    Share,
    /// <summary>The share of the canvas's two views.</summary>
    Canvas,
}

/// <summary>
/// A divider on show. For a share divider, <see cref="Path"/> leads from the zone's root to the
/// split and <see cref="Index"/> is the part before it; <see cref="CellA"/> and <see cref="CellB"/>
/// name the two parts' boxes (<see cref="WorkbenchFrame.Cells"/>), which the script measures.
/// </summary>
public sealed record WbDivider(WbRect Box, WbDividerKind Kind, WbAxis Axis, WbZone? Zone, IReadOnlyList<int> Path, int Index, double Value)
{
    /// <summary>The id of the first part's cell.</summary>
    public string CellA => WorkbenchFrame.CellId(Zone, [.. Path, Index]);

    /// <summary>The id of the second part's cell.</summary>
    public string CellB => WorkbenchFrame.CellId(Zone, [.. Path, Index + 1]);
}

/// <summary>Everything the wide workbench draws for one view: where each thing goes.</summary>
public sealed record WorkbenchFrame(
    WbRect Canvas,
    WbRect? Beside,
    IReadOnlyList<WbStackBox> Stacks,
    IReadOnlyList<WbDivider> Dividers,
    IReadOnlyDictionary<string, WbRect> Cells,
    IReadOnlySet<WbZone> Zones)
{
    /// <summary>The id of the box of a split's part.</summary>
    public static string CellId(WbZone? zone, IReadOnlyList<int> path) => $"{zone}:{string.Join(".", path)}";

    /// <summary>The cell of the canvas's whole room.</summary>
    public const string CanvasCell = "canvas";
    /// <summary>The cell of the main view's part of the canvas, with a second view beside it.</summary>
    public const string CanvasMainCell = "canvas-main";
    /// <summary>The cell of the second view's part of the canvas.</summary>
    public const string CanvasBesideCell = "canvas-beside";
}

/// <summary>
/// Lays out the wide workbench (UI2-A2) from a layout, for one view: the zones around the
/// canvas (the bottom under everything, as the timeline was), each zone's tree of stacks, the
/// dividers, the floating panels, and one panel filling everything when maximized. Pure: the
/// component only places what this returns.
/// </summary>
public static class WorkbenchGeometry
{
    /// <summary>
    /// The zones' sizes as the CSS variables the frame's lengths use: the arrangement's fraction,
    /// never under the zone's floor (<c>--wb-left-min</c> and its kin, set by the stylesheet in
    /// rem: what the zone's content needs, as UI1 drew it).
    /// </summary>
    public static string ZoneSizes(WorkbenchLayout layout) => string.Join(";",
        new[] { (WbZone.Left, "left"), (WbZone.Right, "right"), (WbZone.Bottom, "bottom") }.Select(z =>
            $"--wb-{z.Item2}:max({new WbLen(layout.Sizes.GetValueOrDefault(z.Item1) * 100).Css}, var(--wb-{z.Item2}-min))"));

    /// <summary>
    /// The frame of <paramref name="view"/>. <paramref name="has"/> says whether a panel has
    /// something to show here (a panel without content is left out like a hidden one);
    /// <paramref name="active"/> picks the open tab among a stack's panels on show.
    /// </summary>
    public static WorkbenchFrame Compute(
        WorkbenchLayout layout, EditorView view, WorkbenchPanelRegistry registry,
        Func<string, bool> has, Func<IReadOnlyList<string>, string> active,
        bool bottomFolded, string? maximized)
    {
        var besideView = WorkbenchOps.BesideOf(layout, view);
        bool Shown(string id) => has(id) && WorkbenchOps.IsShown(layout, view, besideView, id, registry);

        var stacks = new List<WbStackBox>();
        var dividers = new List<WbDivider>();
        var cells = new Dictionary<string, WbRect>();
        var zonesShown = new HashSet<WbZone>();

        if (maximized is not null && Shown(maximized))
        {
            var only = new[] { maximized };
            stacks.Add(new WbStackBox(WbRect.Whole, only, maximized, WorkbenchOps.Locate(layout, maximized)?.Zone, false, false));
            return new WorkbenchFrame(WbRect.Whole, null, stacks, dividers, cells, zonesShown);
        }

        bool ZoneHas(WbZone z) => layout.Zones.TryGetValue(z, out var root)
                                  && WorkbenchOps.Stacks(root).Any(s => s.Panels.Any(Shown));

        var full = WbLen.Full;
        var bottom = !ZoneHas(WbZone.Bottom) ? new WbLen(0)
            : bottomFolded ? new WbLen(0, 1)
            : WbLen.Of(WbZone.Bottom);
        var left = ZoneHas(WbZone.Left) ? WbLen.Of(WbZone.Left) : new WbLen(0);
        var right = ZoneHas(WbZone.Right) ? WbLen.Of(WbZone.Right) : new WbLen(0);
        var top = full - bottom;

        var zoneRects = new Dictionary<WbZone, WbRect>
        {
            [WbZone.Left] = new(new(0), new(0), left, top),
            [WbZone.Right] = new(full - right, new(0), right, top),
            [WbZone.Bottom] = new(new(0), top, full, bottom),
        };
        foreach (var z in zoneRects.Keys)
            if (ZoneHas(z)) zonesShown.Add(z);

        // Each divider sits in a gutter: what it separates gives up half of it on that side, so
        // the strip to grab never lies over a control.
        var hasLeft = zonesShown.Contains(WbZone.Left);
        var hasRight = zonesShown.Contains(WbZone.Right);
        var hasBottom = zonesShown.Contains(WbZone.Bottom) && !bottomFolded;
        var zoneGaps = new Dictionary<WbZone, WbGaps>
        {
            [WbZone.Left] = new(End: true, Bottom: hasBottom),
            [WbZone.Right] = new(Start: true, Bottom: hasBottom),
            [WbZone.Bottom] = new(Top: hasBottom),
        };

        foreach (var (zone, root) in layout.Zones)
        {
            if (!zonesShown.Contains(zone)) continue;
            var folded = zone == WbZone.Bottom && bottomFolded;
            Place(root, zoneRects[zone], zone, [], folded, zoneGaps[zone]);
        }

        // The zones' dividers, on the canvas's edges (a thin strip the stylesheet centres on the line).
        if (zonesShown.Contains(WbZone.Left))
            dividers.Add(new WbDivider(new WbRect(left, new(0), new(0), top), WbDividerKind.Zone, WbAxis.Row, WbZone.Left, [], 0, layout.Sizes[WbZone.Left]));
        if (zonesShown.Contains(WbZone.Right))
            dividers.Add(new WbDivider(new WbRect(full - right, new(0), new(0), top), WbDividerKind.Zone, WbAxis.Row, WbZone.Right, [], 0, layout.Sizes[WbZone.Right]));
        if (zonesShown.Contains(WbZone.Bottom) && !bottomFolded)
            dividers.Add(new WbDivider(new WbRect(new(0), top, full, new(0)), WbDividerKind.Zone, WbAxis.Column, WbZone.Bottom, [], 0, layout.Sizes[WbZone.Bottom]));

        var canvas = new WbRect(left, new(0), full - left - right, top);
        var canvasGaps = new WbGaps(Start: hasLeft, End: hasRight, Bottom: hasBottom);
        WbRect? beside = null;
        // The canvas's whole room (what a panel dropped on the canvas measures), and with a second
        // view its two parts (what its divider measures), before their gutters.
        cells[WorkbenchFrame.CanvasCell] = canvas.Inset(canvasGaps);
        if (besideView is not null)
        {
            var share = layout.Canvas.Split;
            if (layout.Canvas.Axis == WbAxis.Row)
            {
                var w = canvas.W * share;
                var second = canvas with { X = canvas.X + w, W = canvas.W - w };
                cells[WorkbenchFrame.CanvasMainCell] = canvas with { W = w };
                cells[WorkbenchFrame.CanvasBesideCell] = second;
                dividers.Add(new WbDivider(new WbRect(second.X, canvas.Y, new(0), canvas.H), WbDividerKind.Canvas, WbAxis.Row, null, [], 0, share));
                beside = second.Inset(canvasGaps with { Start = true });
                canvas = (canvas with { W = w }).Inset(canvasGaps with { End = true });
            }
            else
            {
                var h = canvas.H * share;
                var second = canvas with { Y = canvas.Y + h, H = canvas.H - h };
                cells[WorkbenchFrame.CanvasMainCell] = canvas with { H = h };
                cells[WorkbenchFrame.CanvasBesideCell] = second;
                dividers.Add(new WbDivider(new WbRect(canvas.X, second.Y, canvas.W, new(0)), WbDividerKind.Canvas, WbAxis.Column, null, [], 0, share));
                beside = second.Inset(canvasGaps with { Top = true });
                canvas = (canvas with { H = h }).Inset(canvasGaps with { Bottom = true });
            }
        }
        else canvas = canvas.Inset(canvasGaps);

        foreach (var f in layout.Floats)
            if (Shown(f.Panel))
                stacks.Add(new WbStackBox(new WbRect(new(f.X * 100), new(f.Y * 100), new(f.W * 100), new(f.H * 100)),
                    [f.Panel], f.Panel, null, true, false));

        return new WorkbenchFrame(canvas, beside, stacks, dividers, cells, zonesShown);

        // The cells keep the whole part (the script measures them to turn a drag into shares); the
        // stacks take the part less its gutters.
        void Place(WbNode node, WbRect box, WbZone zone, List<int> path, bool folded, WbGaps gaps)
        {
            cells[WorkbenchFrame.CellId(zone, path)] = box;
            switch (node)
            {
                case WbStack s:
                    var on = s.Panels.Where(Shown).ToList();
                    if (on.Count > 0) stacks.Add(new WbStackBox(box.Inset(gaps), on, active(on), zone, false, folded));
                    break;
                case WbSplit sp:
                    // Only the parts with something on show take room; their shares are scaled up.
                    var parts = Enumerable.Range(0, sp.Children.Count)
                        .Where(i => WorkbenchOps.Stacks(sp.Children[i]).Any(st => st.Panels.Any(Shown)))
                        .ToList();
                    // A folded zone is one header high: one above another cannot fit, so only the first part shows.
                    if (folded && sp.Axis == WbAxis.Column && parts.Count > 1) parts = [parts[0]];
                    var total = parts.Sum(i => sp.Sizes[i]);
                    var offset = 0.0;
                    bool DividerAfter(int n) => n < parts.Count - 1 && !folded && parts[n + 1] == parts[n] + 1;
                    for (var n = 0; n < parts.Count; n++)
                    {
                        var i = parts[n];
                        var share = sp.Sizes[i] / total;
                        var child = sp.Axis == WbAxis.Row
                            ? box with { X = box.X + box.W * offset, W = box.W * share }
                            : box with { Y = box.Y + box.H * offset, H = box.H * share };
                        var before = n > 0 && DividerAfter(n - 1);
                        var after = DividerAfter(n);
                        var childGaps = sp.Axis == WbAxis.Row
                            ? gaps with { Start = n == 0 ? gaps.Start : before, End = n == parts.Count - 1 ? gaps.End : after }
                            : gaps with { Top = n == 0 ? gaps.Top : before, Bottom = n == parts.Count - 1 ? gaps.Bottom : after };
                        Place(sp.Children[i], child, zone, [.. path, i], folded, childGaps);
                        offset += share;
                        if (DividerAfter(n))
                        {
                            var line = sp.Axis == WbAxis.Row
                                ? new WbRect(box.X + box.W * offset, box.Y, new(0), box.H)
                                : new WbRect(box.X, box.Y + box.H * offset, box.W, new(0));
                            dividers.Add(new WbDivider(line, WbDividerKind.Share, sp.Axis, zone, [.. path], i, sp.Sizes[i] / (sp.Sizes[i] + sp.Sizes[i + 1])));
                        }
                    }
                    break;
            }
        }
    }
}
