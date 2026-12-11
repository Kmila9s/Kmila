using System.Globalization;
using System.Net;
using System.Text;
using Kmila.Shared.Models;
using Kmila.Shared.Services.Waveform;

namespace Kmila.Shared.Services;

/// <summary>
/// Builds a self-contained SVG document of a waveform — labels, traces, and
/// ruler all in one file — for the Export-to-PDF/PNG/SVG flow. Distinct from
/// <c>WaveformViewer</c>'s on-screen renderer (which mixes HTML labels with
/// per-row SVG tracks) because exported files have to render identically
/// wherever they're pasted, with no external CSS or DOM scaffolding.
///
/// The traces themselves are drawn by <see cref="WaveTraceGeometry"/>, the same code the viewer
/// uses, so an export follows the chosen <see cref="WaveStyle"/> and number base. The clipping
/// mirrors the viewer's windowed mode so a "10 µs to 30 µs" export looks the same as scrolling
/// that window in the live UI: transitions outside the window are skipped, and each clipped
/// signal enters at its real level (taken from the most recent transition at or before
/// <c>viewStartFs</c>) instead of re-baselining to whatever its first stored sample happened to be.
/// </summary>
public static class WaveformExporter
{
    private const int LabelWidth  = 200;
    private const int TitleHeight = 28;
    private const int RowHeight        = 40;
    private const int ClassicRowHeight = 28;
    private const int RulerHeight = 22;
    private const int Pad         = 8;

    /// <summary>
    /// Builds the SVG document for a single page (one time slice). Multi-page
    /// exports call this once per slice.
    /// </summary>
    /// <param name="data">Source waveform.</param>
    /// <param name="viewStartFs">Inclusive window start, fs.</param>
    /// <param name="viewEndFs">Exclusive window end, fs.</param>
    /// <param name="trackWidthPx">Pixel width of the trace column.</param>
    /// <param name="includeClock">When false, signals named clk/clock are
    /// skipped — matches the viewer's eye-toggle so exported pages reflect
    /// what the user is currently looking at.</param>
    /// <param name="title">Top-line title (project name + range).</param>
    /// <param name="style">How the traces are drawn (the viewer's choice; Kmila's style by default).</param>
    /// <param name="label">A bus value's text in the chosen base; by default the label stored with the transition.</param>
    public static string BuildSvgFs(
        WaveformData data,
        long viewStartFs,
        long viewEndFs,
        int trackWidthPx,
        bool includeClock,
        string title,
        WaveStyle style = WaveStyle.Kmila,
        Func<WaveformSignal, WaveformTransition, string?>? label = null)
    {
        label ??= static (_, t) => t.Label;
        int rowHeight = style == WaveStyle.Classic ? ClassicRowHeight : RowHeight;
        // Filter clocks early so layout dimensions match what we draw.
        var signals = data.Signals
            .Where(s => includeClock || !IsClockName(s.Name))
            .ToList();

        int totalWidth  = Pad * 2 + LabelWidth + trackWidthPx;
        int totalHeight = Pad * 2 + TitleHeight + rowHeight * signals.Count + RulerHeight;

        var sb = new StringBuilder(8192);
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{totalWidth}\" height=\"{totalHeight}\" ");
        sb.Append(CultureInfo.InvariantCulture,
            $"viewBox=\"0 0 {totalWidth} {totalHeight}\" font-family=\"ui-monospace, Menlo, Consolas, monospace\">\n");

        // Solid white background — guarantees the export looks the same when
        // pasted onto dark word-processor canvases or rendered by tools that
        // don't honour transparent SVG backgrounds.
        sb.Append(CultureInfo.InvariantCulture,
            $"<rect x=\"0\" y=\"0\" width=\"{totalWidth}\" height=\"{totalHeight}\" fill=\"#ffffff\" />\n");

        // Title bar
        sb.Append(CultureInfo.InvariantCulture,
            $"<text x=\"{Pad}\" y=\"{Pad + 18}\" font-size=\"13\" fill=\"#1f2937\" font-weight=\"600\">");
        sb.Append(WebUtility.HtmlEncode(title));
        sb.Append("</text>\n");

        int bodyX = Pad;
        int bodyY = Pad + TitleHeight;

        // Per-signal rows
        for (int i = 0; i < signals.Count; i++)
        {
            var sig = signals[i];
            int rowY = bodyY + i * rowHeight;

            DrawLabel(sb, sig, bodyX, rowY, rowHeight);
            DrawTrace(sb, sig, new TraceBox(bodyX + LabelWidth, rowY, trackWidthPx, rowHeight),
                viewStartFs, viewEndFs, style, t => label(sig, t));
        }

        // Ruler row
        int rulerY = bodyY + signals.Count * rowHeight;
        DrawRuler(sb, bodyX + LabelWidth, rulerY, trackWidthPx, viewStartFs, viewEndFs);

        sb.Append("</svg>\n");
        return sb.ToString();
    }

    /// <summary>
    /// Compatibility in ns (UI2-B4, rule 34 of the handoff): <see cref="BuildSvgFs"/> over the view from
    /// the start of nanosecond <paramref name="viewStartNs"/> to the start of <paramref name="viewEndNs"/>.
    /// </summary>
    public static string BuildSvg(
        WaveformData data,
        long viewStartNs,
        long viewEndNs,
        int trackWidthPx,
        bool includeClock,
        string title,
        WaveStyle style = WaveStyle.Kmila,
        Func<WaveformSignal, WaveformTransition, string?>? label = null)
        => BuildSvgFs(data, WaveformData.StartOfNs(viewStartNs), WaveformData.StartOfNs(viewEndNs),
            trackWidthPx, includeClock, title, style, label);

    /// <summary>
    /// Generates the (start, end) windows for a multi-page split. When
    /// <paramref name="pageSpanFs"/> is null or ≥ the full range, returns
    /// a single window covering [<paramref name="rangeStartFs"/>,
    /// <paramref name="rangeEndFs"/>]. Otherwise emits consecutive
    /// non-overlapping pages of <paramref name="pageSpanFs"/> each, with
    /// the last page possibly shorter so the export matches the user's
    /// requested range exactly.
    /// </summary>
    public static IEnumerable<(long startFs, long endFs)> PaginateRange(
        long rangeStartFs, long rangeEndFs, long? pageSpanFs)
    {
        if (rangeEndFs <= rangeStartFs) yield break;

        long span = rangeEndFs - rangeStartFs;
        if (pageSpanFs == null || pageSpanFs.Value <= 0 || pageSpanFs.Value >= span)
        {
            yield return (rangeStartFs, rangeEndFs);
            yield break;
        }

        long page = pageSpanFs.Value;
        for (long start = rangeStartFs; start < rangeEndFs; start += page)
        {
            long end = Math.Min(start + page, rangeEndFs);
            yield return (start, end);
        }
    }

    // ─── Label column ──────────────────────────────────────────────────────

    private static void DrawLabel(StringBuilder sb, WaveformSignal signal, int x, int y, int rowHeight)
    {
        // Port-direction chip (small rounded pill, mirrors the on-screen
        // .waveform-signal-chip styling — colours match so an exported page
        // and a screenshot of the live viewer read as siblings).
        var (chipBg, chipFg) = ChipColours(signal.PortType);
        const int chipW = 56;
        const int chipH = 16;
        int chipY = y + (rowHeight - chipH) / 2;

        sb.Append(CultureInfo.InvariantCulture,
            $"<rect x=\"{x}\" y=\"{chipY}\" width=\"{chipW}\" height=\"{chipH}\" rx=\"8\" fill=\"{chipBg}\" />\n");
        sb.Append(CultureInfo.InvariantCulture,
            $"<text x=\"{x + chipW / 2}\" y=\"{chipY + chipH - 4}\" text-anchor=\"middle\" font-size=\"9\" font-weight=\"700\" fill=\"{chipFg}\">");
        sb.Append(WebUtility.HtmlEncode(signal.PortType));
        sb.Append("</text>\n");

        // Signal name (left-aligned next to chip)
        int nameX = x + chipW + 8;
        sb.Append(CultureInfo.InvariantCulture,
            $"<text x=\"{nameX}\" y=\"{y + rowHeight / 2 + 4}\" font-size=\"12\" font-weight=\"600\" fill=\"#1f2937\">");
        sb.Append(WebUtility.HtmlEncode(signal.Name));
        sb.Append("</text>\n");

        // Bit-width hint for vectors (e.g. [8])
        if (signal.HasBits)
        {
            int widthX = nameX + EstimateTextWidth(signal.Name, 12) + 6;
            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{widthX}\" y=\"{y + rowHeight / 2 + 4}\" font-size=\"10\" fill=\"#64748b\">[{signal.BitWidth}]</text>\n");
        }
    }

    private static (string bg, string fg) ChipColours(string portType) => portType switch
    {
        "IN"       => ("#dbeafe", "#1d4ed8"), // blue
        "OUT"      => ("#fef3c7", "#b45309"), // amber
        "INOUT"    => ("#ede9fe", "#7c3aed"), // purple
        "INTERNAL" => ("#f1f5f9", "#475569"), // slate
        _          => ("#f1f5f9", "#475569")
    };

    // Crude proportional-font width estimate for monospace-ish layout —
    // good enough for placing the bit-width hint without measuring text in
    // a real layout engine. Each char ≈ 0.55 × font-size for monospace.
    private static int EstimateTextWidth(string text, int fontSize)
        => (int)Math.Ceiling(text.Length * fontSize * 0.55);

    // ─── Trace column ──────────────────────────────────────────────────────

    private static void DrawTrace(StringBuilder sb, WaveformSignal signal, TraceBox box,
        long viewStartFs, long viewEndFs, WaveStyle style, Func<WaveformTransition, string?> label)
    {
        // Classic: the faint grid at the ruler's divisions. Kmila: a faint baseline so the row is
        // visible even if the signal has no transitions in this window.
        if (style == WaveStyle.Classic)
            WaveTraceGeometry.AppendGrid(sb, box, "#eef0f3");
        else
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{box.X}\" y1=\"{box.Y + box.Height / 2}\" x2=\"{box.X + box.Width}\" y2=\"{box.Y + box.Height / 2}\" stroke=\"#e5e7eb\" stroke-dasharray=\"2 4\" />\n");

        if (WaveTraceGeometry.SliceFs(signal, viewStartFs, viewEndFs) is not { } w) return;

        var color = WaveTraceGeometry.ColorFor(signal, style);
        WaveTraceGeometry.AppendTraceFs(sb, style, signal, w.Entry, w.HaveEntry, w.Points, viewStartFs, viewEndFs, box,
            new TracePaint(Stroke: color, Text: "#1f2937", Unknown: "#f59e0b", Error: "#dc2626"), label);
        sb.Append('\n');
    }

    private static bool IsClockName(string name) => ClockPortPolicy.IsClockPortName(name);

    // ─── Ruler ─────────────────────────────────────────────────────────────

    private static void DrawRuler(StringBuilder sb,
        int trackX, int rulerY, int widthPx,
        long viewStartFs, long viewEndFs)
    {
        // The same divisions as the viewer's ruler and the classic grid.
        int labelCount = WaveTraceGeometry.TickCount(widthPx);
        for (int i = 0; i <= labelCount; i++)
        {
            double frac = (double)i / labelCount;
            double x = trackX + frac * widthPx;
            long fs = WaveformData.RulerTickFs(viewStartFs, viewEndFs, i, labelCount);
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{x:0.##}\" y1=\"{rulerY}\" x2=\"{x:0.##}\" y2=\"{rulerY + 5}\" stroke=\"#94a3b8\" />\n");
            var anchor = i == 0 ? "start" : (i == labelCount ? "end" : "middle");
            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{x:0.##}\" y=\"{rulerY + 17}\" text-anchor=\"{anchor}\" font-size=\"10\" fill=\"#64748b\">");
            sb.Append(WaveformData.FormatTime(fs));
            sb.Append("</text>\n");
        }
    }

}
