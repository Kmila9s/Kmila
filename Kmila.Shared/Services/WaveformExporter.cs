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
/// <c>viewStartNs</c>) instead of re-baselining to whatever its first stored sample happened to be.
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
    /// <param name="viewStartNs">Inclusive window start, ns.</param>
    /// <param name="viewEndNs">Exclusive window end, ns.</param>
    /// <param name="trackWidthPx">Pixel width of the trace column.</param>
    /// <param name="includeClock">When false, signals named clk/clock are
    /// skipped — matches the viewer's eye-toggle so exported pages reflect
    /// what the user is currently looking at.</param>
    /// <param name="title">Top-line title (project name + range).</param>
    /// <param name="style">How the traces are drawn (the viewer's choice; Kmila's style by default).</param>
    /// <param name="label">A bus value's text in the chosen base; by default the label stored with the transition.</param>
    public static string BuildSvg(
        WaveformData data,
        long viewStartNs,
        long viewEndNs,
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

        long spanNs = viewEndNs - viewStartNs;
        if (spanNs <= 0) spanNs = 1; // safety: avoid divide-by-zero on degenerate ranges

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
                viewStartNs, viewEndNs, style, t => label(sig, t));
        }

        // Ruler row
        int rulerY = bodyY + signals.Count * rowHeight;
        DrawRuler(sb, bodyX + LabelWidth, rulerY, trackWidthPx, viewStartNs, viewEndNs, spanNs);

        sb.Append("</svg>\n");
        return sb.ToString();
    }

    /// <summary>
    /// Generates the (start, end) windows for a multi-page split. When
    /// <paramref name="pageSpanNs"/> is null or ≥ the full range, returns
    /// a single window covering [<paramref name="rangeStartNs"/>,
    /// <paramref name="rangeEndNs"/>]. Otherwise emits consecutive
    /// non-overlapping pages of <paramref name="pageSpanNs"/> each, with
    /// the last page possibly shorter so the export matches the user's
    /// requested range exactly.
    /// </summary>
    public static IEnumerable<(long startNs, long endNs)> PaginateRange(
        long rangeStartNs, long rangeEndNs, long? pageSpanNs)
    {
        if (rangeEndNs <= rangeStartNs) yield break;

        long span = rangeEndNs - rangeStartNs;
        if (pageSpanNs == null || pageSpanNs.Value <= 0 || pageSpanNs.Value >= span)
        {
            yield return (rangeStartNs, rangeEndNs);
            yield break;
        }

        long page = pageSpanNs.Value;
        for (long start = rangeStartNs; start < rangeEndNs; start += page)
        {
            long end = Math.Min(start + page, rangeEndNs);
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
        if (signal.BitWidth > 1)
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
        long viewStartNs, long viewEndNs, WaveStyle style, Func<WaveformTransition, string?> label)
    {
        // Classic: the faint grid at the ruler's divisions. Kmila: a faint baseline so the row is
        // visible even if the signal has no transitions in this window.
        if (style == WaveStyle.Classic)
            WaveTraceGeometry.AppendGrid(sb, box, "#eef0f3");
        else
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{box.X}\" y1=\"{box.Y + box.Height / 2}\" x2=\"{box.X + box.Width}\" y2=\"{box.Y + box.Height / 2}\" stroke=\"#e5e7eb\" stroke-dasharray=\"2 4\" />\n");

        // Transitions to draw. Long runs (on-disk archive) whose page starts before
        // the in-memory window read the page from the archive: the entry level plus
        // the in-range transitions — full fidelity, bounded by the page's range.
        IReadOnlyList<WaveformTransition> trs = signal.Transitions;
        if (signal.Archive != null &&
            (signal.Transitions.Count == 0 || viewStartNs < signal.Transitions[0].TimeNs))
        {
            var page = new List<WaveformTransition>();
            if (signal.TransitionAtOrBefore(viewStartNs) is { } pageEntry) page.Add(pageEntry);
            page.AddRange(signal.Archive.ReadRange(viewStartNs + 1, viewEndNs));
            trs = page;
        }

        if (trs.Count == 0) return;

        // Entry level (last transition at or before viewStart) so a partially-clipped signal
        // starts at its real value, not whatever its first stored sample is; then the
        // transitions inside the window.
        WaveformTransition entry = trs[0];
        bool haveEntry = false;
        var inside = new List<WaveformTransition>();
        foreach (var t in trs)
        {
            if (t.TimeNs <= viewStartNs) { entry = t; haveEntry = true; continue; }
            if (t.TimeNs > viewEndNs) break;
            inside.Add(t);
        }

        var color = WaveTraceGeometry.ColorFor(signal, style);
        WaveTraceGeometry.AppendTrace(sb, style, signal, entry, haveEntry, inside, viewStartNs, viewEndNs, box,
            new TracePaint(Stroke: color, Text: "#1f2937", Unknown: "#f59e0b", Error: "#dc2626"), label);
        sb.Append('\n');
    }

    private static bool IsClockName(string name) => ClockPortPolicy.IsClockPortName(name);

    // ─── Ruler ─────────────────────────────────────────────────────────────

    private static void DrawRuler(StringBuilder sb,
        int trackX, int rulerY, int widthPx,
        long viewStartNs, long viewEndNs, long spanNs)
    {
        // The same divisions as the viewer's ruler and the classic grid.
        int labelCount = WaveTraceGeometry.TickCount(widthPx);
        for (int i = 0; i <= labelCount; i++)
        {
            double frac = (double)i / labelCount;
            double x = trackX + frac * widthPx;
            long ns = viewStartNs + (long)(frac * spanNs);
            sb.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{x:0.##}\" y1=\"{rulerY}\" x2=\"{x:0.##}\" y2=\"{rulerY + 5}\" stroke=\"#94a3b8\" />\n");
            var anchor = i == 0 ? "start" : (i == labelCount ? "end" : "middle");
            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{x:0.##}\" y=\"{rulerY + 17}\" text-anchor=\"{anchor}\" font-size=\"10\" fill=\"#64748b\">");
            sb.Append(WaveformData.FormatNs(ns));
            sb.Append("</text>\n");
        }
    }

}
