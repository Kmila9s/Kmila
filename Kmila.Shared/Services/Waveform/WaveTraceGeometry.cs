using System.Globalization;
using System.Net;
using System.Text;
using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Waveform;

/// <summary>How a waveform trace is drawn (UI1-D3).</summary>
public enum WaveStyle
{
    /// <summary>Kmila's own style: a step for single bits; a bus is one line with a pinch at each change and its value above it.</summary>
    Kmila,

    /// <summary>
    /// The classic look of waveform viewers such as GTKWave or Surfer: compact rows, a bus drawn as one
    /// hexagon per value with the value inside, undefined values outlined in the error colour, a faint
    /// fill under a 1 and a faint vertical grid.
    /// </summary>
    Classic,
}

/// <summary>The box one trace is drawn in, in SVG units.</summary>
public readonly record struct TraceBox(double X, double Y, double Width, double Height);

/// <summary>What a trace draws in a time window (<see cref="WaveTraceGeometry.Slice"/>).</summary>
/// <param name="Entry">The level at the window's left edge, or the first change when none comes before it.</param>
/// <param name="HaveEntry">True when <paramref name="Entry"/> really is the level at the left edge.</param>
/// <param name="Points">The changes inside the window, time ascending.</param>
public readonly record struct TraceWindow(WaveformTransition Entry, bool HaveEntry, IReadOnlyList<WaveformTransition> Points);

/// <summary>
/// The colours of one trace. On screen they may be CSS variables (<c>var(--err)</c>); an exported
/// file needs literal colours because it is rendered with no style sheet.
/// </summary>
/// <param name="Stroke">The signal's colour.</param>
/// <param name="Text">Value text inside a bus.</param>
/// <param name="Unknown">Kmila style: the dashed line of an undefined single bit.</param>
/// <param name="Error">Classic style: outline and text of an undefined value.</param>
public readonly record struct TracePaint(string Stroke, string Text, string Unknown, string Error);

/// <summary>
/// The one implementation of how a signal's trace is drawn, shared by the on-screen waveform viewer
/// and the exported image (<see cref="WaveformExporter"/>), so both follow the chosen
/// <see cref="WaveStyle"/> and the chosen number base. It only writes SVG elements into the given
/// box; the caller owns the &lt;svg&gt; element, the label column and the ruler.
/// </summary>
public static class WaveTraceGeometry
{
    /// <summary>Narrowest Kmila-style bus plateau, in SVG units, that gets its value written.</summary>
    private const double MinKmilaLabelWidth = 24;

    /// <summary>
    /// The width a monospace label needs, in SVG units: about 0.62 em per character plus a margin.
    /// A label wider than its plateau is not written, so it never runs into its neighbours.
    /// </summary>
    private static double LabelWidth(string text, double charWidth, double margin) => text.Length * charWidth + margin;

    /// <summary>Classic style: widest chamfer of a bus hexagon, in SVG units.</summary>
    private const double MaxChamfer = 4;

    /// <summary>Classic style: a bus value narrower than this is merged into a filled block (too dense to read).</summary>
    private const double DenseWidth = 3;

    private const string MonoFont = "ui-monospace, Menlo, monospace";

    /// <summary>
    /// The signal's colour, the same on screen and in an exported file: clocks green, inputs blue,
    /// outputs amber, everything else slate. In <see cref="WaveStyle.Kmila"/> every bus is purple; in
    /// <see cref="WaveStyle.Classic"/> a bus keeps the colour of its direction (internal signals violet).
    /// </summary>
    public static string ColorFor(WaveformSignal signal, WaveStyle style)
    {
        if (ClockPortPolicy.IsClockPortName(signal.Name)) return "#10b981";
        // Buses and enumerations (both drawn as labelled lanes) share the bus colour.
        if (style == WaveStyle.Kmila && (signal.BitWidth > 1 || signal.IsEnum)) return "#a855f7";
        return signal.PortType switch
        {
            "IN" => "#3c82f6",
            "OUT" => "#f59e0b",
            _ => style == WaveStyle.Classic ? "#a855f7" : "#94a3b8",
        };
    }

    /// <summary>
    /// How many divisions the time ruler has across <paramref name="widthPx"/>: about one label per
    /// 80 units so labels such as «1.23 µs» never overlap, between 2 and 12. The classic grid uses
    /// the same divisions so its lines meet the ruler's ticks.
    /// </summary>
    public static int TickCount(double widthPx) => Math.Clamp((int)(widthPx / 80), 2, 12);

    /// <summary>Classic style: the faint vertical grid lines of one row, at the ruler's divisions.</summary>
    public static void AppendGrid(StringBuilder sb, TraceBox box, string stroke)
    {
        int n = TickCount(box.Width);
        for (int i = 1; i < n; i++)
        {
            double x = box.X + (double)i / n * box.Width;
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{F(x)}\" y1=\"{F(box.Y)}\" x2=\"{F(x)}\" y2=\"{F(box.Y + box.Height)}\" stroke=\"{stroke}\" stroke-width=\"1\" />");
        }
    }

    /// <summary>
    /// The part of <paramref name="signal"/> a trace of [<paramref name="viewStartFs"/>,
    /// <paramref name="viewEndFs"/>] draws: the level it enters with (the last change at or before the
    /// start, so a clipped signal starts at its real value) and the changes inside. A long run whose
    /// window starts before the in-memory changes reads that page from its on-disk archive. Null when
    /// the signal never changes. Shared by the exported image and the Inicio preview.
    /// </summary>
    public static TraceWindow? SliceFs(WaveformSignal signal, long viewStartFs, long viewEndFs)
    {
        IReadOnlyList<WaveformTransition> trs = signal.Transitions;
        if (signal.Archive != null &&
            (signal.Transitions.Count == 0 || viewStartFs < signal.Transitions[0].TimeFs))
        {
            var page = new List<WaveformTransition>();
            if (signal.TransitionAtOrBeforeFs(viewStartFs) is { } pageEntry) page.Add(pageEntry);
            page.AddRange(signal.Archive.ReadRangeFs(viewStartFs + 1, viewEndFs));
            trs = page;
        }
        if (trs.Count == 0) return null;

        WaveformTransition entry = trs[0];
        bool haveEntry = false;
        var inside = new List<WaveformTransition>();
        foreach (var t in trs)
        {
            if (t.TimeFs <= viewStartFs) { entry = t; haveEntry = true; continue; }
            if (t.TimeFs > viewEndFs) break;
            inside.Add(t);
        }
        return new TraceWindow(entry, haveEntry, inside);
    }

    /// <summary>
    /// Compatibility in ns (UI2-B4, rule 34 of the handoff): <see cref="SliceFs"/> over the view from
    /// the start of nanosecond <paramref name="viewStartNs"/> to the start of <paramref name="viewEndNs"/>.
    /// </summary>
    public static TraceWindow? Slice(WaveformSignal signal, long viewStartNs, long viewEndNs)
        => SliceFs(signal, WaveformData.StartOfNs(viewStartNs), WaveformData.StartOfNs(viewEndNs));

    /// <summary>
    /// Writes the trace of <paramref name="signal"/> in <paramref name="box"/>.
    /// </summary>
    /// <param name="entry">The level at the left edge (the last change at or before <paramref name="viewStartFs"/>, or the first change when there is none).</param>
    /// <param name="haveEntry">True when <paramref name="entry"/> really is the level at the left edge; a bus writes that value only then.</param>
    /// <param name="points">The changes inside the window, time ascending.</param>
    /// <param name="label">The text of a bus value in the chosen base, or null for none.</param>
    public static void AppendTraceFs(StringBuilder sb, WaveStyle style, WaveformSignal signal,
        WaveformTransition entry, bool haveEntry, IReadOnlyList<WaveformTransition> points,
        long viewStartFs, long viewEndFs, TraceBox box, TracePaint paint,
        Func<WaveformTransition, string?> label)
    {
        long spanFs = Math.Max(1, viewEndFs - viewStartFs);
        double X(long fs) => box.X + (double)(fs - viewStartFs) / spanFs * box.Width;
        bool isBit = signal.DataType == "std_logic";

        if (style == WaveStyle.Kmila)
        {
            if (isBit) AppendKmilaBit(sb, entry, points, X, box, paint);
            else AppendKmilaBus(sb, entry, haveEntry, points, X, box, paint, label);
            return;
        }

        var segments = Segments(entry, haveEntry, points, X, box, label);
        if (isBit) AppendClassicBit(sb, segments, box, paint, ClockPortPolicy.IsClockPortName(signal.Name));
        // An enumeration has no number: its value is known when it has a literal.
        else AppendClassicBus(sb, segments, box, paint, knownByText: signal.IsEnum);
    }

    /// <summary>
    /// Compatibility in ns (rule 34): <see cref="AppendTraceFs"/> over the view from the start of
    /// nanosecond <paramref name="viewStartNs"/> to the start of <paramref name="viewEndNs"/>.
    /// </summary>
    public static void AppendTrace(StringBuilder sb, WaveStyle style, WaveformSignal signal,
        WaveformTransition entry, bool haveEntry, IReadOnlyList<WaveformTransition> points,
        long viewStartNs, long viewEndNs, TraceBox box, TracePaint paint,
        Func<WaveformTransition, string?> label)
        => AppendTraceFs(sb, style, signal, entry, haveEntry, points,
            WaveformData.StartOfNs(viewStartNs), WaveformData.StartOfNs(viewEndNs), box, paint, label);

    // ─── Kmila style ────────────────────────────────────────────────────

    private static double KmilaPad(TraceBox box) => box.Height / 10.0;

    /// <summary>
    /// A step function in one continuous path of <c>L</c> commands (horizontal at the level, vertical
    /// at the change). A run of points at the same level writes nothing until the level changes, so a
    /// long idle signal does not write one command per sample. Undefined stretches go to a second,
    /// dashed path at mid height.
    /// </summary>
    private static void AppendKmilaBit(StringBuilder sb, WaveformTransition entry,
        IReadOnlyList<WaveformTransition> points, Func<long, double> x, TraceBox box, TracePaint paint)
    {
        double pad = KmilaPad(box);
        double LevelY(double? v) => v.HasValue ? (v.Value >= 0.5 ? box.Y + pad : box.Y + box.Height - pad) : box.Y + box.Height / 2.0;

        var solid = new StringBuilder();
        var dashed = new StringBuilder();
        bool onDashed = !entry.Value.HasValue;
        double curY = LevelY(entry.Value);
        var target = onDashed ? dashed : solid;
        target.Append(CultureInfo.InvariantCulture, $"M {F(box.X)} {F(curY)} ");

        foreach (var t in points)
        {
            bool nextDashed = !t.Value.HasValue;
            double nextY = LevelY(t.Value);
            if (nextDashed == onDashed && nextY.Equals(curY)) continue; // same level: nothing to draw yet

            double tx = x(t.TimeFs);
            target.Append(CultureInfo.InvariantCulture, $"L {F(tx)} {F(curY)} ");
            if (nextDashed != onDashed)
            {
                // Pen up on one path, pen down on the other at the same point.
                var other = nextDashed ? dashed : solid;
                other.Append(CultureInfo.InvariantCulture, $"M {F(tx)} {F(curY)} ");
                target = other;
                onDashed = nextDashed;
            }
            if (!nextY.Equals(curY))
            {
                target.Append(CultureInfo.InvariantCulture, $"L {F(tx)} {F(nextY)} ");
                curY = nextY;
            }
        }
        target.Append(CultureInfo.InvariantCulture, $"L {F(box.X + box.Width)} {F(curY)} ");

        if (solid.Length > 0)
            sb.Append(CultureInfo.InvariantCulture, $"<path d=\"{solid}\" fill=\"none\" stroke=\"{paint.Stroke}\" stroke-width=\"2\" stroke-linejoin=\"miter\" stroke-linecap=\"butt\" />");
        if (dashed.Length > 0)
            sb.Append(CultureInfo.InvariantCulture, $"<path d=\"{dashed}\" fill=\"none\" stroke=\"{paint.Unknown}\" stroke-width=\"2\" stroke-dasharray=\"4 3\" />");
    }

    /// <summary>
    /// A bus: one line at mid height with a pinch at every change, and the value written in each
    /// plateau wide enough to hold it (the leading plateau only when its value is really known).
    /// </summary>
    private static void AppendKmilaBus(StringBuilder sb, WaveformTransition entry, bool haveEntry,
        IReadOnlyList<WaveformTransition> points, Func<long, double> x, TraceBox box, TracePaint paint,
        Func<WaveformTransition, string?> label)
    {
        double mid = box.Y + box.Height / 2.0;
        double hi = box.Y + KmilaPad(box);
        double right = box.X + box.Width;

        var d = new StringBuilder();
        d.Append(CultureInfo.InvariantCulture, $"M {F(box.X)} {F(mid)} ");
        foreach (var t in points)
        {
            double tx = x(t.TimeFs);
            d.Append(CultureInfo.InvariantCulture, $"L {F(tx - 3)} {F(mid)} L {F(tx)} {F(hi)} L {F(tx + 3)} {F(mid)} ");
        }
        d.Append(CultureInfo.InvariantCulture, $"L {F(right)} {F(mid)}");
        sb.Append(CultureInfo.InvariantCulture, $"<path d=\"{d}\" fill=\"none\" stroke=\"{paint.Stroke}\" stroke-width=\"2\" />");

        void Text(double x0, double x1, string? text)
        {
            // 0.62 em at 10 units (an enumeration's literal or a wide hex value can be long).
            if (string.IsNullOrEmpty(text) || x1 - x0 < Math.Max(MinKmilaLabelWidth, LabelWidth(text, 6.2, 6))) return;
            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{F((x0 + x1) / 2)}\" y=\"{F(mid + 4)}\" text-anchor=\"middle\" font-size=\"10\" font-family=\"{MonoFont}\" fill=\"{paint.Text}\">{WebUtility.HtmlEncode(text)}</text>");
        }

        if (haveEntry) Text(box.X, points.Count > 0 ? x(points[0].TimeFs) : right, label(entry));
        for (int i = 0; i < points.Count; i++)
            Text(x(points[i].TimeFs), i + 1 < points.Count ? x(points[i + 1].TimeFs) : right, label(points[i]));
    }

    // ─── Classic style ──────────────────────────────────────────────────

    /// <summary>One stretch of constant value: from <paramref name="X0"/> to <paramref name="X1"/>.</summary>
    private readonly record struct Segment(double X0, double X1, double? Value, string? Text);

    private static double ClassicPad(TraceBox box) => box.Height * 0.19;

    /// <summary>
    /// The stretches of constant value across the box, consecutive equal values merged (the decimated
    /// window repeats a value as first/min/max/last of a pixel column). The stretch before the first
    /// change is drawn only when its value is known (<paramref name="haveEntry"/>).
    /// </summary>
    private static List<Segment> Segments(WaveformTransition entry, bool haveEntry,
        IReadOnlyList<WaveformTransition> points, Func<long, double> x, TraceBox box,
        Func<WaveformTransition, string?> label)
    {
        var list = new List<Segment>(points.Count + 1);
        double right = box.X + box.Width;

        void Add(double x0, double x1, WaveformTransition t)
        {
            x0 = Math.Max(box.X, x0);
            x1 = Math.Min(right, x1);
            if (x1 <= x0) return;
            var text = label(t);
            if (list.Count > 0)
            {
                var last = list[^1];
                if (Nullable.Equals(last.Value, t.Value) && last.Text == text && last.X1 >= x0)
                {
                    list[^1] = last with { X1 = x1 };
                    return;
                }
            }
            list.Add(new Segment(x0, x1, t.Value, text));
        }

        if (haveEntry) Add(box.X, points.Count > 0 ? x(points[0].TimeFs) : right, entry);
        for (int i = 0; i < points.Count; i++)
            Add(x(points[i].TimeFs), i + 1 < points.Count ? x(points[i + 1].TimeFs) : right, points[i]);
        return list;
    }

    /// <summary>
    /// A single bit: a thin step for known values with a faint fill under each 1 (not for clocks, where
    /// it would only flicker), and an undefined stretch drawn as an outlined hexagon in the error colour.
    /// </summary>
    private static void AppendClassicBit(StringBuilder sb, List<Segment> segments, TraceBox box, TracePaint paint, bool isClock)
    {
        double pad = ClassicPad(box);
        double top = box.Y + pad, bot = box.Y + box.Height - pad;

        var step = new StringBuilder();
        var fill = new StringBuilder();
        double? prevY = null;
        foreach (var s in segments)
        {
            if (!s.Value.HasValue)
            {
                AppendHexagon(sb, s, top, bot, paint, unknown: true);
                prevY = null;
                continue;
            }
            bool high = s.Value.Value >= 0.5;
            double y = high ? top : bot;
            if (prevY is { } py && !py.Equals(y))
                step.Append(CultureInfo.InvariantCulture, $"L {F(s.X0)} {F(y)} ");
            else if (prevY is null)
                step.Append(CultureInfo.InvariantCulture, $"M {F(s.X0)} {F(y)} ");
            step.Append(CultureInfo.InvariantCulture, $"L {F(s.X1)} {F(y)} ");
            prevY = y;
            if (high && !isClock)
                fill.Append(CultureInfo.InvariantCulture, $"M {F(s.X0)} {F(top)} H {F(s.X1)} V {F(bot)} H {F(s.X0)} Z ");
        }
        if (fill.Length > 0)
            sb.Append(CultureInfo.InvariantCulture, $"<path d=\"{fill}\" fill=\"{paint.Stroke}\" fill-opacity=\"0.1\" stroke=\"none\" />");
        if (step.Length > 0)
            sb.Append(CultureInfo.InvariantCulture, $"<path d=\"{step}\" fill=\"none\" stroke=\"{paint.Stroke}\" stroke-width=\"1.6\" stroke-linejoin=\"miter\" stroke-linecap=\"butt\" />");
    }

    /// <summary>
    /// A bus: one hexagon per value with the value inside when it fits. Values too narrow to tell apart
    /// (a fast counter seen from afar) are merged into one filled block.
    /// </summary>
    private static void AppendClassicBus(StringBuilder sb, List<Segment> segments, TraceBox box, TracePaint paint, bool knownByText)
    {
        double pad = ClassicPad(box);
        double top = box.Y + pad, bot = box.Y + box.Height - pad;
        double? denseFrom = null, denseTo = null;

        void FlushDense()
        {
            if (denseFrom is { } a && denseTo is { } b)
                sb.Append(CultureInfo.InvariantCulture,
                    $"<rect x=\"{F(a)}\" y=\"{F(top)}\" width=\"{F(b - a)}\" height=\"{F(bot - top)}\" fill=\"{paint.Stroke}\" fill-opacity=\"0.35\" />");
            denseFrom = denseTo = null;
        }

        foreach (var s in segments)
        {
            if (s.X1 - s.X0 < DenseWidth)
            {
                denseFrom ??= s.X0;
                denseTo = s.X1;
                continue;
            }
            FlushDense();
            bool known = s.Value.HasValue || (knownByText && !string.IsNullOrEmpty(s.Text));
            AppendHexagon(sb, s, top, bot, paint, unknown: !known);
        }
        FlushDense();
    }

    /// <summary>One value as a hexagon (chamfered at both ends), with its text centred when it fits.</summary>
    private static void AppendHexagon(StringBuilder sb, Segment s, double top, double bot, TracePaint paint, bool unknown)
    {
        double w = s.X1 - s.X0;
        double c = Math.Min(MaxChamfer, w / 3);
        double mid = (top + bot) / 2;
        string shape = unknown
            ? $"fill=\"none\" stroke=\"{paint.Error}\" stroke-width=\"1.3\" stroke-dasharray=\"3 3\""
            : $"fill=\"{paint.Stroke}\" fill-opacity=\"0.12\" stroke=\"{paint.Stroke}\" stroke-width=\"1.3\"";
        sb.Append(CultureInfo.InvariantCulture,
            $"<path d=\"M {F(s.X0)} {F(mid)} L {F(s.X0 + c)} {F(top)} L {F(s.X1 - c)} {F(top)} L {F(s.X1)} {F(mid)} L {F(s.X1 - c)} {F(bot)} L {F(s.X0 + c)} {F(bot)} Z\" {shape} />");

        // 0.62 em at 11 units, rounded up, plus the chamfers.
        if (string.IsNullOrEmpty(s.Text) || w < LabelWidth(s.Text, 7, 8)) return;
        sb.Append(CultureInfo.InvariantCulture,
            $"<text x=\"{F((s.X0 + s.X1) / 2)}\" y=\"{F(mid + 4)}\" text-anchor=\"middle\" font-size=\"11\" font-family=\"{MonoFont}\" fill=\"{(unknown ? paint.Error : paint.Text)}\">{WebUtility.HtmlEncode(s.Text)}</text>");
    }

    /// <summary>A coordinate as SVG wants it: invariant culture, at most two decimals.</summary>
    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
