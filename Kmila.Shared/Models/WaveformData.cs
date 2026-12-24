using Interpreter.Ir;
using Parser.Models;
using Interpreter.Engine;
using Interpreter.Engine.Models;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Models;
using System.Text.Json.Serialization;
using static Parser.Models.Constants;

namespace Kmila.Shared.Models;

/// <summary>
/// View-model for waveform display. Contains signal data arrays and time labels
/// ready for Chart.js consumption via BlazorBootstrap LineChart.
/// </summary>
public class WaveformData
{
    /// <summary>
    /// All signals with their chart-ready data.
    /// </summary>
    public List<WaveformSignal> Signals { get; init; } = new();

    /// <summary>
    /// How the design's language compares its names (G45, UI queue P20): the run's (<see cref="SignalHistory.Names"/>).
    /// Not stored with a snapshot (its JSON keeps its shape, rule 36): a reloaded one, VHDL until v3.3.2, ignores case.
    /// </summary>
    [JsonIgnore]
    public IrNames Names { get; set; } = IrNames.CaseInsensitive;

    /// <summary>
    /// The run this waveform shows while its engine history is at hand (UI queue P20): the viewer then exports the engine's
    /// own VCD (<see cref="SignalHistory.ExportToVcd"/>, GHDL's hierarchy of scopes). Null for a stored run or a lesson's.
    /// </summary>
    [JsonIgnore]
    public LiveRun? Run { get; set; }

    /// <summary>
    /// (Deprecated.) Time labels for the legacy Chart.js categorical X-axis.
    /// The SVG viewer derives its own ruler from <see cref="TotalFs"/>; kept as an
    /// empty list for JSON-shape compatibility with older snapshot payloads.
    /// </summary>
    public List<string> TimeLabels { get; init; } = new();

    /// <summary>
    /// The last instant of the run shown, in femtoseconds. Mutable because the live
    /// merge path grows the X-axis as new transitions arrive — see
    /// <see cref="MergeFrom"/>.
    /// </summary>
    public ulong TotalFs { get; set; }

    /// <summary>
    /// Per-signal append watermark used by the live merge path. Indexed by
    /// the original <see cref="Variable"/> reference (the simulator keeps a
    /// stable instance per signal for the run's lifetime). Private, so
    /// System.Text.Json's default public-only contract leaves it alone —
    /// snapshots round-trip through <see cref="SerializedForm"/> only.
    /// </summary>
    private readonly Dictionary<IrSignal, int> _liveWatermarks = new();

    /// <summary>Rows of each live signal (one, or one per record field), computed once.</summary>
    private readonly Dictionary<IrSignal, IReadOnlyList<WaveRow>> _liveRows = new();

    /// <summary>The waveform rows each live signal feeds (aligned with <see cref="_liveRows"/>).</summary>
    private readonly Dictionary<IrSignal, WaveformSignal[]> _liveSignals = new();

    /// <summary>
    /// Name → signal index for O(1) lookup during the live <see cref="MergeFrom"/>
    /// path. Built lazily from <see cref="Signals"/> on first merge and kept in
    /// sync as new signals are discovered mid-run. Replaces the previous
    /// per-signal <c>Signals.FirstOrDefault(s =&gt; s.Name == name)</c> scan, which
    /// was O(signals²) every 200 ms tick and a contributor to the live-render
    /// stall on designs with many signals. Purely a visualization optimisation —
    /// the merged data is identical.
    /// </summary>
    private Dictionary<string, WaveformSignal>? _byName;

    /// <summary>The instant <paramref name="fs"/> in whole nanoseconds (rounded down).</summary>
    public static long NsAt(ulong fs) => (long)(fs / (ulong)PhysicalTime.FsPerNs);

    /// <summary>
    /// An engine instant (<see cref="SimTime.Fs"/>) as the waveform keeps it: femtoseconds in a
    /// <c>long</c>. A run longer than <see cref="long.MaxValue"/> fs (about 2.5 hours of simulated
    /// time) cannot be drawn; that is reported, never wrapped.
    /// </summary>
    public static long FsOf(ulong fs) => fs <= long.MaxValue ? (long)fs
        : throw new OverflowException(
            $"The waveform cannot hold the instant {PhysicalTime.Readable(fs)}: it keeps times in femtoseconds up to " +
            $"{PhysicalTime.Readable(long.MaxValue)}. Shorten the run (its stop time) to draw it.");

    /// <summary>The nanosecond that contains <paramref name="fs"/> (rounded toward minus infinity).</summary>
    public static long NsFloor(long fs) => Math.DivRem(fs, PhysicalTime.FsPerNs) is var (q, r) && r < 0 ? q - 1 : q;

    /// <summary>The first nanosecond that starts at or after <paramref name="fs"/>.</summary>
    public static long NsCeiling(long fs) => -NsFloor(-Math.Max(fs, long.MinValue + 1));

    /// <summary>The first femtosecond of nanosecond <paramref name="ns"/>, saturated to the <c>long</c> range.</summary>
    public static long StartOfNs(long ns) =>
        ns >= long.MaxValue / PhysicalTime.FsPerNs ? long.MaxValue
        : ns <= long.MinValue / PhysicalTime.FsPerNs ? long.MinValue
        : ns * PhysicalTime.FsPerNs;

    /// <summary>
    /// The last femtosecond of nanosecond <paramref name="ns"/>, saturated to the <c>long</c> range: the instant
    /// the ns-based queries read, so "the value at <c>t</c> ns" is the value once every event of that
    /// nanosecond has happened (what the viewer showed when it drew whole nanoseconds).
    /// </summary>
    public static long EndOfNs(long ns) =>
        ns >= long.MaxValue / PhysicalTime.FsPerNs ? long.MaxValue
        : ns < long.MinValue / PhysicalTime.FsPerNs ? long.MinValue
        : ns * PhysicalTime.FsPerNs + (PhysicalTime.FsPerNs - 1);

    /// <summary>The instant, in femtoseconds, of time <paramref name="ns"/>.</summary>
    public static ulong FsAt(double ns) => ns <= 0 ? 0 : (ulong)(ns * PhysicalTime.FsPerNs);

    /// <summary>
    /// An instant in femtoseconds as people read it, in the largest unit that keeps it at or above 1
    /// (<c>40 ns</c>, <c>1.5 µs</c>, <c>2 ms</c>, <c>1 s</c>, <c>1.003 ns</c>, <c>250 ps</c>, <c>3 fs</c>): the
    /// waveform's axis, its export, the timeline's step time and the inspector's "value at" line.
    /// A whole nanosecond reads exactly as it did when the viewer drew whole ns, with at most two
    /// decimals (<c>0 ns</c>, <c>40 ns</c>, <c>1.23 µs</c>), so the CLI images and the existing texts do
    /// not change; an instant with a sub-ns part keeps three (<c>1.003 ns</c>, not <c>1 ns</c>).
    /// </summary>
    public static string FormatTime(long fs)
    {
        if (fs % PhysicalTime.FsPerNs == 0)
        {
            long ns = fs / PhysicalTime.FsPerNs;
            if (Math.Abs(ns) >= 1_000_000_000) return $"{ns / 1_000_000_000.0:0.##} s";
            if (Math.Abs(ns) >= 1_000_000)     return $"{ns / 1_000_000.0:0.##} ms";
            if (Math.Abs(ns) >= 1_000)         return $"{ns / 1_000.0:0.##} µs";
            return $"{ns} ns";
        }
        // Not a whole nanosecond: the same units, with three decimals.
        decimal d = fs, a = Math.Abs(d);
        if (a >= 1_000_000_000_000_000m) return $"{d / 1_000_000_000_000_000m:0.###} s";
        if (a >= 1_000_000_000_000m)     return $"{d / 1_000_000_000_000m:0.###} ms";
        if (a >= 1_000_000_000m)         return $"{d / 1_000_000_000m:0.###} µs";
        if (a >= PhysicalTime.FsPerNs)   return $"{d / PhysicalTime.FsPerNs:0.###} ns";
        if (a >= PhysicalTime.FsPerPs)   return $"{d / PhysicalTime.FsPerPs:0.###} ps";
        return $"{fs} fs";
    }

    /// <summary>
    /// The instant of division <paramref name="i"/> of <paramref name="divisions"/> of the ruler over
    /// [<paramref name="startFs"/>, <paramref name="endFs"/>], on a round step of the scale so its label
    /// (<see cref="FormatTime(long)"/>) is short. A view of whole nanoseconds with divisions of at least
    /// 1 ns gets whole nanoseconds, as the ruler always did (same images); a deeper zoom rounds
    /// down to the largest power-of-ten femtoseconds within a tenth of a division.
    /// </summary>
    public static long RulerTickFs(long startFs, long endFs, int i, int divisions)
    {
        long spanFs = Math.Max(1, endFs - startFs);
        double frac = (double)i / Math.Max(1, divisions);
        long grain = RulerGrainFs(startFs, spanFs, divisions);
        if (grain == PhysicalTime.FsPerNs)
            return startFs + (long)(frac * (spanFs / PhysicalTime.FsPerNs)) * PhysicalTime.FsPerNs;
        return startFs + (long)(frac * spanFs) / grain * grain;
    }

    /// <summary>
    /// The label of division <paramref name="i"/> of the ruler over [<paramref name="startFs"/>,
    /// <paramref name="endFs"/>] drawn <paramref name="widthPx"/> wide: its instant
    /// (<see cref="RulerTickFs"/>) with the decimals of what the ruler can resolve, the coarser of its
    /// ticks' grain and one pixel. Every label of one ruler is written to the same resolution, so an
    /// axis never mixes 2 and 3 decimals. The viewer's ruler and the exported image share it.
    /// </summary>
    public static string RulerLabel(long startFs, long endFs, int i, int divisions, int widthPx)
    {
        long spanFs = Math.Max(1, endFs - startFs);
        long grain = RulerGrainFs(startFs, spanFs, divisions);
        long perPixel = Pow10Floor(spanFs / Math.Max(1, widthPx));
        return FormatTime(RulerTickFs(startFs, endFs, i, divisions), Math.Max(grain, perPixel));
    }

    /// <summary>
    /// What a ruler's ticks round down to: 1 ns for a view of whole nanoseconds with divisions of at
    /// least 1 ns (the ruler of whole ns, same images); otherwise, on a deep zoom, the power-of-ten
    /// femtoseconds of about a tenth of a division.
    /// </summary>
    private static long RulerGrainFs(long startFs, long spanFs, int divisions)
    {
        long step = spanFs / Math.Max(1, divisions);
        bool wholeNs = startFs % PhysicalTime.FsPerNs == 0 && spanFs % PhysicalTime.FsPerNs == 0 && step >= PhysicalTime.FsPerNs;
        return wholeNs ? PhysicalTime.FsPerNs : Pow10Floor(step / 10);
    }

    /// <summary>The largest power of ten at or below <paramref name="fs"/> (1 for anything below 10).</summary>
    private static long Pow10Floor(long fs)
    {
        long p = 1;
        while (p <= fs / 10) p *= 10;
        return p;
    }

    /// <summary>The units an instant is read in, largest first: the one that keeps it at or above 1 is used.</summary>
    private static readonly (long PerFs, string Unit)[] TimeUnits =
    [
        (PhysicalTime.UnitFs["sec"], " s"), (PhysicalTime.UnitFs["ms"], " ms"), (PhysicalTime.UnitFs["us"], " µs"),
        (PhysicalTime.UnitFs["ns"], " ns"), (PhysicalTime.UnitFs["ps"], " ps"), (PhysicalTime.UnitFs["fs"], " fs"),
    ];

    /// <summary>
    /// An instant in femtoseconds written to the resolution it is read at, <paramref name="resolutionFs"/>
    /// (a ruler's grain, the femtoseconds under one pixel of the cursor): the unit of
    /// <see cref="FormatTime(long)"/> and just the decimals that resolution can tell apart, with no
    /// trailing zeros (at 1 ns: <c>1.234 µs</c>; at 10 µs: <c>833 µs</c>; at 10 ps: <c>1.25 ns</c>).
    /// <c>app.js</c> <c>formatTime(fs, resFs)</c> mirrors it for the cursor chip.
    /// </summary>
    public static string FormatTime(long fs, long resolutionFs)
    {
        if (fs == 0) return "0 ns";
        decimal a = Math.Abs((decimal)fs);
        var (per, unit) = TimeUnits.First(u => a >= u.PerFs);
        int decimals = 0;
        for (long r = Math.Max(1, resolutionFs); r < per; r *= 10) decimals++;
        decimal value = Math.Round((decimal)fs / per, decimals, MidpointRounding.AwayFromZero);
        return value.ToString("0.###############", System.Globalization.CultureInfo.InvariantCulture) + unit;
    }

    /// <summary>The length of the run in whole nanoseconds, its last instant included.</summary>
    public long TotalNs => NsAt(TotalFs) + 1;

    /// <summary>
    /// The right edge of the full view, in fs: one unit past the end of the run, so the last change has
    /// room (the view the viewer and the previews open with). The unit is the largest of 1 ns, 1 ps and
    /// 1 fs that the run's length reaches: a run of at least 1 ns ends at the end of its last nanosecond,
    /// as when the viewer drew whole ns (same images); a run of 5 ps ends at 6 ps instead of at 1 ns,
    /// where it would sit squeezed against the left edge.
    /// </summary>
    public long ViewEndFs
    {
        get
        {
            if (TotalFs == 0 || TotalFs >= (ulong)PhysicalTime.FsPerNs) return StartOfNs(TotalNs);
            long total = (long)TotalFs, unit = total >= PhysicalTime.FsPerPs ? PhysicalTime.FsPerPs : 1;
            return (total / unit + 1) * unit;
        }
    }

    /// <summary>
    /// Maximum transitions retained per signal in the LIVE incremental merge
    /// (<see cref="MergeFrom"/>). Bounds memory on long / free-running sims — the
    /// live waveform becomes a rolling window of the most recent transitions
    /// (the root-cause fix for the long-running freeze + crash; this was a second
    /// unbounded copy of the signal history). The one-shot
    /// <see cref="FromSignalHistory"/> builder and JSON snapshots are unaffected,
    /// so stored runs still replay in full. 0 / negative = unbounded. Default 5000
    /// matches the engine's <c>SignalHistory.MaxSamplesPerSignal</c> and the
    /// replay <c>LiveDocFrameCap</c>.
    /// </summary>
    public int MaxLiveTransitionsPerSignal { get; set; } = 5000;

    // SourceHistory used to live here as a back-reference to the simulator's
    // SignalHistory for VCD export, but it's never actually read — VCD export
    // goes through Builder.SimulationHistory directly. Holding it kept the
    // entire raw signal history (multi-MB per run) rooted for as long as the
    // WaveformData lived; removed to stop the leak.

    /// <summary>
    /// JSON round-trip used by <c>SimulationSnapshotStore</c> to persist and
    /// replay runs. Keeps every rendered transition so the stored run replays
    /// pixel-identically to the original.
    /// </summary>
    public string ToJson()
    {
        var payload = new SerializedForm
        {
            TotalFs     = TotalFs,
            Signals     = Signals
        };
        return System.Text.Json.JsonSerializer.Serialize(payload,
            new System.Text.Json.JsonSerializerOptions { WriteIndented = false });
    }

    /// <summary>Deserializes a <see cref="WaveformData"/> from its JSON form, or null if invalid.</summary>
    /// <param name="json">JSON produced by <c>ToJson</c>.</param>
    /// <returns>The deserialized waveform, or null.</returns>
    public static WaveformData? FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var payload = System.Text.Json.JsonSerializer.Deserialize<SerializedForm>(json);
            if (payload == null) return null;
            return new WaveformData
            {
                Signals     = payload.Signals ?? new(),
                TimeLabels  = new(),
                // Snapshots stored before v3.2.3 count ticks: of TickFs fs, or (before v3.2.0) of TimescaleNs ns.
                TotalFs     = payload.TotalFs > 0 ? payload.TotalFs
                    : payload.TotalTicks * (ulong)(payload.TickFs > 0 ? payload.TickFs : Math.Max(1, payload.TimescaleNs) * PhysicalTime.FsPerNs),
            };
        }
        catch (System.Text.Json.JsonException ex)
        {
            // A stored run that is not valid JSON reads as "no waveform"; the reason is logged.
            System.Diagnostics.Trace.TraceWarning($"[WaveformData] a stored waveform is not valid JSON (line {ex.LineNumber}): {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// JSON-serialisation DTO for <see cref="WaveformData"/>. Decoupled from the public
    /// shape so the on-disk format can evolve without breaking the in-memory contract.
    /// </summary>
    private sealed class SerializedForm
    {
        /// <summary>The last instant captured by the waveform, in femtoseconds.</summary>
        public ulong TotalFs { get; set; }
        /// <summary>Ticks captured, as snapshots stored before v3.2.3 wrote it (read only).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public ulong TotalTicks { get; set; }
        /// <summary>Femtoseconds per tick, as snapshots stored before v3.2.3 wrote it (read only).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public long TickFs { get; set; }
        /// <summary>Nanoseconds per tick, as snapshots stored before v3.2.0 wrote it (read only).</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int TimescaleNs { get; set; }
        /// <summary>Per-signal sampled transitions.</summary>
        public List<WaveformSignal>? Signals { get; set; }
    }

    /// <summary>
    /// Creates an empty live waveform that callers grow incrementally by
    /// calling <see cref="MergeFrom"/> on each progress tick. The Editor
    /// uses this for real-time display — the SVG viewer reads
    /// <see cref="Signals"/> and <see cref="TotalFs"/> on every render
    /// and so picks up appended transitions automatically.
    /// </summary>
    public static WaveformData CreateEmpty() => new();

    /// <summary>
    /// Appends transitions that have arrived in <paramref name="history"/>
    /// since the last call. New signals discovered mid-run are inserted
    /// (signals are then re-sorted by port direction so the Y-order stays
    /// stable across renders). Idempotent: re-running with no new entries
    /// is a cheap no-op via the per-signal watermarks.
    ///
    /// Returns <c>true</c> when the merge appended at least one transition
    /// or added a new signal — the live-update path uses this to skip
    /// <see cref="Microsoft.AspNetCore.Components.ComponentBase.StateHasChanged"/>
    /// on no-op fires (e.g. periodic ticks while the simulator is paused).
    /// </summary>
    public bool MergeFrom(SignalHistory history)
    {
        var trackedSignals = history.GetTrackedSignals();
        bool addedSignal = false;
        bool appendedAny = false;
        ulong maxFs = 0;

        // Lazily build the name→signal index from whatever is already in
        // Signals (e.g. after a snapshot reload), then keep it in sync below.
        if (_byName == null)
        {
            Names = history.Names;
            _byName = new Dictionary<string, WaveformSignal>(Signals.Count, Names.Comparer);
            foreach (var s in Signals) _byName[s.Name] = s;
        }

        foreach (var signal in trackedSignals)
        {
            if (!_liveRows.TryGetValue(signal, out var rows))
                _liveRows[signal] = rows = RowsOf(signal);
            if (!_liveSignals.TryGetValue(signal, out var sigs))
                _liveSignals[signal] = sigs = new WaveformSignal[rows.Count];
            for (int r = 0; r < rows.Count; r++)
            {
                if (sigs[r] is not null) continue;
                var row = rows[r];
                if (!_byName.TryGetValue(row.Name, out var sig))
                {
                    sig = row.NewSignal(PortTypeOf(signal));
                    Signals.Add(sig);
                    _byName[row.Name] = sig;
                    addedSignal = true;
                }
                sigs[r] = sig;
            }

            int from = _liveWatermarks.GetValueOrDefault(signal, 0);
            // Capture so the inner closure can flip the outer-scope flag.
            bool localAppended = false;
            int newCount = history.ReadSince(signal, from, (time, raw) =>
            {
                if (time.Fs > maxFs) maxFs = time.Fs;
                long fs = FsOf(time.Fs);
                var sample = SampleOf(rows, raw);
                for (int r = 0; r < rows.Count; r++)
                    localAppended |= AppendLive(sigs[r], fs, rows[r].Project(sample));
            });
            _liveWatermarks[signal] = newCount;
            if (localAppended) appendedAny = true;

            // Long-run safety cap (2026-11-06): bound the live transition list so a
            // long / free-running sim keeps bounded memory — the live waveform
            // becomes a rolling window of the most recent transitions. Batched
            // front-eviction (amortized O(1)) keeps Transitions contiguous and
            // ascending, so IndexAtOrBefore / GetWindow stay valid. The watermark
            // indexes SignalHistory (not this list), so eviction here never
            // disturbs it. MaxLiveTransitionsPerSignal <= 0 opts into unbounded.
            foreach (var sig in sigs)
            {
                var transitions = sig.Transitions;
                if (MaxLiveTransitionsPerSignal > 0 && transitions.Count > MaxLiveTransitionsPerSignal)
                {
                    int remove = Math.Max(1, MaxLiveTransitionsPerSignal / 8);
                    if (remove > transitions.Count) remove = transitions.Count;
                    transitions.RemoveRange(0, remove);
                }
            }
        }

        // Grow the X-axis to whatever we've now seen.
        if (maxFs > TotalFs) TotalFs = maxFs;

        // Re-sort the signal list when new entries appeared so the Y-order
        // (IN → OUT → INOUT → INTERNAL, alphabetical inside each group)
        // stays stable as the simulator registers signals lazily.
        if (addedSignal)
        {
            Signals.Sort((a, b) =>
            {
                int oa = SortOrderForPortString(a.PortType);
                int ob = SortOrderForPortString(b.PortType);
                int c = oa.CompareTo(ob);
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
            });
        }

        return appendedAny || addedSignal;
    }

    /// <summary>
    /// Appends one live sample to <paramref name="sig"/> with the step-function
    /// rules: samples at the same instant (the deltas of one femtosecond) keep the last value, an
    /// unchanged state is skipped. True when the transition list changed.
    /// </summary>
    private static bool AppendLive(WaveformSignal sig, long fs, object? value, int sourceLine = 0)
    {
        var transitions = sig.Transitions;
        double? val = ConvertToChartValue(value, sig.DataType, sig.BitWidth);
        string? lbl = (sig.DataType != "std_logic" && value != null)
            ? FormatDisplayLabel(value, sig.DataType, sig.BitWidth)
            : null;
        // Display-only per-bit string for buses — see the static path in
        // FromSignalHistory and WaveformTransition.Bits. Not exported.
        // A std_logic keeps its character too, so a metavalue shows as itself (Z, U, W…), not X.
        string? bits = sig.DataType is "std_logic_vector" or "std_logic" ? value?.ToString() : null;

        // Same-instant collapse: the deltas of one femtosecond → keep the last value.
        if (transitions.Count > 0 && transitions[^1].TimeFs == fs)
        {
            transitions[^1] = WaveformTransition.AtFs(fs, val, lbl, sourceLine, bits);
            return true;
        }
        // Same-state skip: the step function only cares about real changes.
        if (transitions.Count > 0 && Equals(val, transitions[^1].Value) &&
            string.Equals(lbl, transitions[^1].Label, StringComparison.Ordinal))
            return false;
        transitions.Add(WaveformTransition.AtFs(fs, val, lbl, sourceLine, bits));
        return true;
    }

    /// <summary>
    /// The row order of a port type (<see cref="PortTypeOf"/>): inputs first, then outputs
    /// (and buffers), then bidirectional, and finally internal signals.
    /// </summary>
    private static int SortOrderForPortString(string port) => port switch
    {
        "IN"    => 0,
        "OUT" or "BUFFER" => 1,
        "INOUT" => 2,
        _       => 3
    };

    /// <summary>
    /// Creates WaveformData from a SignalHistory produced by the simulation engine,
    /// collapsing the deltas of each instant to its last value.
    /// </summary>
    /// <param name="history">The signal history produced by the VHDL simulation engine.</param>
    /// <returns>A new <see cref="WaveformData"/> instance with chart-ready signal data and time labels.</returns>
    public static WaveformData FromSignalHistory(SignalHistory history)
    {
        // Retrieve all signals being tracked and determine the simulation time boundaries
        var trackedSignals = history.GetTrackedSignals();
        var (_, maxTime) = history.GetTimeRange();

        var waveformSignals = new List<WaveformSignal>();

        // Process each signal sorted by port type (IN first, then OUT, INOUT, INTERNAL)
        // and alphabetically within each group
        foreach (var signal in trackedSignals.OrderBy(s => SortOrderForPortString(PortTypeOf(s))).ThenBy(s => s.Name))
        {
            // Phase B+ Deep AST: pull the detailed history including per-
            // transition source lines. Falls back to a 0 source line when
            // the underlying recording wasn't tagged (synthetic / legacy).
            var rawHistory = history.GetSignalHistoryDetailed(signal);
            if (rawHistory.Count == 0) continue;
            string portType = PortTypeOf(signal);

            waveformSignals.AddRange(BuildSignals(RowsOf(signal), portType, rawHistory));
        }

        return new WaveformData
        {
            Signals = waveformSignals,
            TotalFs = maxTime.Fs,
            Names = history.Names,
        };
    }

    /// <summary>
    /// A waveform row of a signal: its name, type/width source and how its value is taken from the signal's sample
    /// (<see cref="SampleOf"/>). A record's field row (<paramref name="OfRecord"/>) reads its bits out of the record's text.
    /// </summary>
    private sealed record WaveRow(string Name, string DataType, int BitWidth, string[]? Literals, Func<object?, object?> Project,
        string? VcdRange = null, string? Scope = null, string? Leaf = null, bool OfRecord = false)
    {
        /// <summary>The empty waveform row this describes.</summary>
        public WaveformSignal NewSignal(string portType) => new()
        {
            Name = Name, DataType = DataType, BitWidth = BitWidth, Literals = Literals, PortType = portType,
            VcdRange = VcdRange, Scope = Scope, Leaf = Leaf,
        };
    }

    /// <summary>
    /// The rows a signal shows: itself, or — for a record — one row per field
    /// (<c>c.cnt</c>, <c>q.a.lo</c>) decoded with the field's type. Shared by the
    /// one-shot and the live builders.
    /// </summary>
    private static IReadOnlyList<WaveRow> RowsOf(IrSignal signal)
    {
        // Where it is declared (P20): a scope below the top shows its rows under it, by their own names.
        string? scope = signal.Place is { Path.Count: > 0 } place ? place.PathText : null;
        string? leafName = scope is null ? null : signal.Place!.Leaf;
        // A record's leaf fields (P19(2)): the IR's, from which the VCD's columns come too (v3.3.1 G1b).
        if (signal.DeclaredType.RecordLeaves is not { Count: > 0 } leaves)
        {
            var (type, width) = Classify(signal);
            return [new WaveRow(signal.Name, type, width, signal.EnumLiterals?.ToArray(), v => v,
                signal is { Type: IrTypeKind.LogicVector, Range: { } range } ? VcdFormat.Range(range) : null, scope, leafName)];
        }
        return [.. leaves.Select(leaf =>
        {
            var (type, width) = Classify(leaf);
            return new WaveRow($"{signal.Name}.{leaf.Path}", type, width, leaf.EnumLiterals?.ToArray(),
                v => v is string all && all.Length >= leaf.Offset + leaf.Width ? leaf.Decode(all.Substring(leaf.Offset, leaf.Width)) : null,
                Scope: scope, Leaf: leafName is null ? null : $"{leafName}.{leaf.Path}", OfRecord: true);
        })];
    }

    /// <summary>What the rows of one signal read a recorded value from: a record's text, made once for all its field rows, or the value itself.</summary>
    private static object? SampleOf(IReadOnlyList<WaveRow> rows, object? value) =>
        rows.Count > 0 && rows[0].OfRecord ? value?.ToString() : value;

    /// <summary>
    /// The waveform rows of a signal from its history: each row's projection takes its value out
    /// of each recorded value (the whole value, or a record field).
    /// </summary>
    private static WaveformSignal[] BuildSignals(IReadOnlyList<WaveRow> rows, string portType,
        List<(SimTime Time, IrValue Value, int SourceLine)> rawHistory)
    {
        // One forward pass over the raw history with the live builder's rules
        // (same-tick deltas keep the last value and its source line; an
        // unchanged state is skipped).
        var sigs = rows.Select(r => r.NewSignal(portType)).ToArray();
        foreach (var entry in rawHistory)
        {
            long fs = FsOf(entry.Time.Fs);
            var sample = SampleOf(rows, entry.Value);
            for (int r = 0; r < rows.Count; r++)
                AppendLive(sigs[r], fs, rows[r].Project(sample), entry.SourceLine);
        }
        return sigs;
    }

    /// <summary>
    /// Resolves a signal's value at the instant <paramref name="fs"/>
    /// using last-write-wins step semantics (the nearest transition at or before
    /// the cursor). Shared by the schematic's Debug-mode wire colouring and the
    /// waveform viewer's value column so both read values identically. Returns
    /// the numeric value and the pre-formatted label (hex/decimal for buses),
    /// both <c>null</c> when the signal has no sample yet at that time.
    /// </summary>
    public static (double? Value, string? Label) ValueAt(WaveformSignal signal, ulong fs)
        => signal.ValueAtFs(FsOf(fs));

    /// <summary>
    /// The full transition in effect at the instant <paramref name="fs"/> (last-write-wins,
    /// nearest at or before), or <c>null</c> when the signal has no sample yet.
    /// Unlike <see cref="ValueAt"/> this exposes the raw per-bit string
    /// (<see cref="WaveformTransition.Bits"/>) so callers can re-format the value
    /// in any radix (dec / hex / bin / oct) rather than being limited to the
    /// pre-formatted hex label.
    /// </summary>
    public static WaveformTransition? TransitionAt(WaveformSignal signal, ulong fs)
        => signal.TransitionAtOrBeforeFs(FsOf(fs));

    /// <summary>
    /// Waveform classification for a simulator signal — the exact metadata
    /// <see cref="FromSignalHistory"/> / <see cref="MergeFrom"/> assign. Shared with
    /// the on-disk trace store so archived transitions are converted identically.
    /// </summary>
    public static (string DataType, int BitWidth, string PortType) DescribeSignal(IrSignal signal)
    {
        var (type, width) = Classify(signal);
        return (type, width, PortTypeOf(signal));
    }

    /// <summary>The port direction shown for a signal (<c>IN</c>, <c>OUT</c>, <c>INOUT</c>, <c>BUFFER</c>), or <c>INTERNAL</c>.</summary>
    public static string PortTypeOf(IrSignal signal) =>
        signal is { Kind: IrObjectKind.Port, PortMode: { } mode } ? mode.ToString().ToUpperInvariant() : "INTERNAL";

    /// <summary>The chart kind and width of a signal, by <see cref="Classify(bool, bool, bool, bool, int)"/>.</summary>
    private static (string DataType, int BitWidth) Classify(IrSignal signal) => Classify(
        isEnum: signal.Type == IrTypeKind.Enum || signal.EnumLiterals is not null,
        isBit: signal.Type is IrTypeKind.Logic or IrTypeKind.Bit or IrTypeKind.Boolean,
        isVector: signal.Type == IrTypeKind.LogicVector,
        isInteger: signal.Type == IrTypeKind.Integer,
        width: signal.Width);

    /// <summary>Chart value for a raw history value (see <see cref="ConvertToChartValue"/>).</summary>
    internal static double? ChartValue(object? value, string dataType, int bitWidth)
        => ConvertToChartValue(value, dataType, bitWidth);

    /// <summary>Display label for a raw history value (see <see cref="FormatDisplayLabel"/>).</summary>
    internal static string? DisplayLabel(object? value, string dataType, int bitWidth)
        => FormatDisplayLabel(value, dataType, bitWidth);

    /// <summary>The chart kind and width of a record's leaf field, by <see cref="Classify(bool, bool, bool, bool, int)"/>.</summary>
    private static (string DataType, int BitWidth) Classify(IrRecordLeaf field) => Classify(
        isEnum: field.Kind == IrTypeKind.Enum || field.EnumLiterals is not null,
        isBit: field.Kind is IrTypeKind.Logic or IrTypeKind.Bit or IrTypeKind.Boolean,
        isVector: field.Kind == IrTypeKind.LogicVector,
        isInteger: field.Kind == IrTypeKind.Integer,
        width: field.Width);

    /// <summary>
    /// The one rule for a waveform row's chart kind and bit width, for signals and record fields
    /// alike (UI2-B3, queue P3). An enumeration is an <c>"enum"</c> lane labelled with its
    /// literal, whatever its width; its width is the bits that encode it (at least 1). Other
    /// rows: <c>"std_logic"</c> for one-bit types, <c>"std_logic_vector"</c>, <c>"integer"</c>, and
    /// by width when the type is unknown; an unconstrained integer is 32 bits, as in the VCD.
    /// </summary>
    private static (string DataType, int BitWidth) Classify(bool isEnum, bool isBit, bool isVector, bool isInteger, int width)
    {
        if (isEnum) return (WaveformSignal.EnumKind, Math.Max(width, 1));
        var type = isBit ? "std_logic"
            : isVector ? "std_logic_vector"
            : isInteger ? WaveformSignal.IntegerKind
            : width > 1 ? "std_logic_vector" : "std_logic";
        return (type, width > 0 ? width : isInteger ? 32 : 1);
    }

    /// <summary>
    /// Converts a signal value to a numeric chart value suitable for Chart.js rendering.
    /// </summary>
    /// <param name="value">The raw signal value from the simulation history.</param>
    /// <param name="dataType">The simplified data type: "std_logic", "std_logic_vector", or "integer".</param>
    /// <param name="bitWidth">The bit width of the signal (used for vector conversions).</param>
    /// <returns>
    /// A double value for charting: 0.0/1.0 for std_logic, the integer value for integers,
    /// the binary-to-long conversion for vectors, or null if the value is undefined or unparseable.
    /// </returns>
    private static double? ConvertToChartValue(object? value, string dataType, int bitWidth)
    {
        if (value == null) return null;

        string str = value.ToString() ?? "";

        // Single-bit signals: map to 0.0 or 1.0 for digital waveform display
        if (dataType == "std_logic")
        {
            return str switch
            {
                "1" or "true" or "True" => 1.0,
                "0" or "false" or "False" => 0.0,
                _ => null
            };
        }

        // Integer signals: parse directly as numeric value
        if (dataType == WaveformSignal.IntegerKind)
        {
            if (int.TryParse(str, out int intVal))
                return intVal;
            return null;
        }

        // std_logic_vector: convert binary string to integer for charting
        // A vector of more than 64 bits has no chart value (Convert.ToInt64 reads at most 64 binary digits).
        if (str.Length <= 64 && str.All(c => c == '0' || c == '1'))
        {
            return Convert.ToInt64(str, 2);
        }

        // Fallback: attempt direct integer parse for non-binary string representations
        if (int.TryParse(str, out int parsed))
            return parsed;

        return null;
    }

    /// <summary>
    /// Formats a signal value into a human-readable display label for chart annotations.
    /// Integers are shown as-is; vectors are converted to zero-padded hexadecimal.
    /// </summary>
    /// <param name="value">The raw signal value to format.</param>
    /// <param name="dataType">The simplified data type: "std_logic", "std_logic_vector", or "integer".</param>
    /// <param name="bitWidth">The bit width of the signal, used to determine hex digit padding.</param>
    /// <returns>A formatted string label, or null if the value is null.</returns>
    private static string? FormatDisplayLabel(object? value, string dataType, int bitWidth)
    {
        if (value == null) return null;
        string str = value.ToString() ?? "";

        // An integer, and an enumeration's literal, read as they are.
        if (dataType is WaveformSignal.IntegerKind or WaveformSignal.EnumKind)
            return str;

        // For vectors, convert binary string to zero-padded hexadecimal
        if (str.All(c => c == '0' || c == '1'))
        {
            // A vector of more than 64 bits is shown in binary (Convert.ToInt64 reads at most 64 binary digits).
            if (str.Length > 64) return str;
            long longVal = Convert.ToInt64(str, 2);
            // Calculate the number of hex digits needed to represent the full bit width
            int hexDigits = (bitWidth + 3) / 4;
            return $"0x{longVal:X}".PadLeft(hexDigits + 2);
        }

        return str;
    }

}

/// <summary>
/// Represents a single signal's waveform data for chart display.
/// </summary>
/// <summary>The engine history of a run and the name of the design it simulated (its VCD's top scope).</summary>
public sealed record LiveRun(SignalHistory History, string Module);

public class WaveformSignal
{
    /// <summary>
    /// Signal name.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Data type: "std_logic", "std_logic_vector", "integer", or "enum" (an enumeration, drawn as
    /// a lane labelled with its literal; since UI2-B3).
    /// </summary>
    public string DataType { get; init; } = "std_logic";

    /// <summary>
    /// Bit width of the signal.
    /// </summary>
    public int BitWidth { get; init; } = 1;

    /// <summary>
    /// A vector's declared range as a VCD writes it after the name (<c>[7:0]</c>, <see cref="VcdFormat.Range"/>; UI queue P20),
    /// kept with a stored run so its export reads as the engine's; null for any other row, and in runs stored before v3.3.2.
    /// </summary>
    public string? VcdRange { get; init; }

    /// <summary>
    /// The scope that declares the signal, as a path of instances, generate copies and blocks (<c>m0.g(0).u</c>; UI queue
    /// P20, from <see cref="IrPlace"/>); null for the top's own and in runs stored before v3.3.2. The viewer groups by it.
    /// </summary>
    public string? Scope { get; init; }

    /// <summary>How deep <see cref="Scope"/> is: 0 for the top's own, 1 for a scope of the top (the viewer's indent).</summary>
    [JsonIgnore]
    public int ScopeDepth => _scopeDepth ??= Scope is null ? 0 : Scope.Count(c => c == '.') + 1;
    private int? _scopeDepth;

    /// <summary>The signal's own name in its <see cref="Scope"/> (<c>inner</c>; a record's field row: <c>p.lo</c>); null when it is <see cref="Name"/>.</summary>
    public string? Leaf { get; init; }

    /// <summary>What a row shows as its name: the name in its scope, else <see cref="Name"/>.</summary>
    [JsonIgnore]
    public string Label => Leaf ?? Name;

    /// <summary>The signal's path in the design, scope and name (<c>h0.s</c>), as the VCD and GHDL write it; the top's own signals are their name.</summary>
    [JsonIgnore]
    public string Path => Scope is null ? Name : $"{Scope}.{Leaf ?? Name}";

    /// <summary>
    /// The literals of an <c>"enum"</c> row in declaration order: a VCD writes a value as its
    /// position, as the engine's VCD does. Null for other rows and for runs saved before UI2-B3.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Literals { get; init; }

    /// <summary>The <see cref="DataType"/> of an enumeration.</summary>
    public const string EnumKind = "enum";

    /// <summary>The <see cref="DataType"/> of an integer: drawn and written (VCD <c>integer 32</c>) as a signed number.</summary>
    public const string IntegerKind = "integer";

    /// <summary>An enumeration: a lane labelled with its literal, with no chart number.</summary>
    [JsonIgnore]
    public bool IsEnum => DataType == EnumKind;

    /// <summary>True for an integer (<see cref="IntegerKind"/>).</summary>
    [JsonIgnore]
    public bool IsInteger => DataType == IntegerKind;

    /// <summary>The row reads as a number in a base (a vector or an integer), not as one bit or a literal.</summary>
    [JsonIgnore]
    public bool HasRadix => DataType is not ("std_logic" or EnumKind);

    /// <summary>The row has bits to show (a width badge, one row per bit): a multi-bit vector or integer, never an enumeration.</summary>
    [JsonIgnore]
    public bool HasBits => BitWidth > 1 && !IsEnum;

    /// <summary>The position of <paramref name="literal"/> in <see cref="Literals"/> (as the engine's VCD writes it), or -1.</summary>
    public int LiteralPosition(string? literal) =>
        Literals is { } lits && literal is not null ? Array.IndexOf(lits, literal) : -1;

    /// <summary>
    /// Port direction: "IN", "OUT", "INOUT", or "INTERNAL".
    /// </summary>
    public string PortType { get; init; } = "INTERNAL";

    /// <summary>
    /// Raw transitions in (time-fs, numeric-value) form — one entry per real
    /// change in the signal's history, with no downsampling. This is what
    /// the SVG waveform renderer plots: a step function from one transition
    /// to the next. Always ordered ascending by <see cref="WaveformTransition.TimeFs"/>,
    /// which the binary-search helpers below rely on.
    /// </summary>
    public List<WaveformTransition> Transitions { get; init; } = new();

    /// <summary>
    /// Index of the last transition at or before the instant <paramref name="fs"/>, or -1
    /// when none exists (the cursor sits before the first transition). O(log N) binary search.
    /// </summary>
    public int IndexAtOrBeforeFs(long fs)
    {
        var t = Transitions;
        int lo = 0, hi = t.Count - 1, res = -1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (t[mid].TimeFs <= fs) { res = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return res;
    }

    /// <summary>
    /// Compatibility in ns (UI2-B4, rule 34 of the handoff): <see cref="IndexAtOrBeforeFs"/> at the
    /// end of nanosecond <paramref name="ns"/>, the meaning it had when the viewer drew whole ns.
    /// </summary>
    public int IndexAtOrBefore(long ns) => IndexAtOrBeforeFs(WaveformData.EndOfNs(ns));

    /// <summary>
    /// Value + formatted label at the instant <paramref name="fs"/> using last-write-wins step
    /// semantics (nearest sample at or before). (null, null) when the signal has no sample yet.
    /// </summary>
    public (double? Value, string? Label) ValueAtFs(long fs)
        => TransitionAtOrBeforeFs(fs) is { } tr ? (tr.Value, tr.Label) : (null, null);

    /// <summary>Compatibility in ns (rule 34): <see cref="ValueAtFs"/> at the end of nanosecond <paramref name="ns"/>.</summary>
    public (double? Value, string? Label) ValueAtNs(long ns) => ValueAtFs(WaveformData.EndOfNs(ns));

    /// <summary>
    /// On-disk history of a long run (long-run Phase 2): when set, it is the
    /// authority for every time BEFORE the first in-memory transition — the
    /// in-memory <see cref="Transitions"/> list is then only the most recent
    /// window. Null (the default, and always for short runs) = the in-memory list
    /// is the whole history, exactly as before. Never serialized: snapshots persist
    /// the in-memory list only.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ITransitionArchive? Archive { get; set; }

    /// <summary>True when <paramref name="fs"/> lies before the in-memory window and an archive covers it.</summary>
    private bool UsesArchive(long fs)
        => Archive != null && (Transitions.Count == 0 || fs < Transitions[0].TimeFs);

    /// <summary>
    /// The transition in effect at the instant <paramref name="fs"/> (nearest at or before),
    /// consulting <see cref="Archive"/> when the time precedes the in-memory window.
    /// Null when the signal has no sample yet at that time.
    /// </summary>
    public WaveformTransition? TransitionAtOrBeforeFs(long fs)
    {
        if (UsesArchive(fs)) return Archive!.LastAtOrBeforeFs(fs);
        int idx = IndexAtOrBeforeFs(fs);
        return idx < 0 ? null : Transitions[idx];
    }

    /// <summary>Compatibility in ns (rule 34): <see cref="TransitionAtOrBeforeFs"/> at the end of nanosecond <paramref name="ns"/>.</summary>
    public WaveformTransition? TransitionAtOrBefore(long ns) => TransitionAtOrBeforeFs(WaveformData.EndOfNs(ns));

    /// <summary>
    /// Every transition of the run in time order: the archive (complete history)
    /// when present, otherwise the in-memory list. For whole-run consumers such as
    /// VCD export. Streams from disk — do not materialize for huge runs.
    /// </summary>
    public IEnumerable<WaveformTransition> AllTransitions()
        => Archive != null ? Archive.ReadRangeFs(long.MinValue, long.MaxValue) : Transitions;

    /// <summary>
    /// Returns only the transitions needed to draw the [<paramref name="startFs"/>,
    /// <paramref name="endFs"/>] window, decimated to roughly one point per pixel
    /// (<paramref name="maxPoints"/> ≈ visible pixel width). The window carries the
    /// entry level (last transition at or before the left edge) so a clipped signal
    /// starts at its real value. This bounds render cost by the viewport width
    /// instead of the total history length — the essence of the windowed viewer.
    ///
    /// Decimation preserves the first and last transition of every pixel bucket
    /// plus the bucket's min- and max-valued samples, so narrow pulses (e.g. a fast
    /// clock at zoomed-out scales) still show up as activity rather than vanishing.
    /// Purely visual: the underlying <see cref="Transitions"/> data is never mutated.
    /// </summary>
    public WaveformWindow GetWindowFs(long startFs, long endFs, int maxPoints)
    {
        // Long-run archive path: the window starts before the in-memory list, so
        // stream the complete history from disk and decimate on the fly (O(buckets)
        // memory regardless of how many transitions the window spans).
        if (UsesArchive(startFs))
            return DecimateStream(Archive!.LastAtOrBeforeFs(startFs),
                                  Archive.ReadRangeFs(startFs == long.MaxValue ? long.MaxValue : startFs + 1, endFs),
                                  startFs, endFs, maxPoints);

        var t = Transitions;
        if (t.Count == 0)
            return new WaveformWindow(default, false, Array.Empty<WaveformTransition>());

        int entryIdx = IndexAtOrBeforeFs(startFs);
        bool haveEntry = entryIdx >= 0;
        WaveformTransition entry = haveEntry ? t[entryIdx] : t[0];

        int first = entryIdx + 1;                 // first transition strictly after startFs
        int last = IndexAtOrBeforeFs(endFs);      // last transition at or before endFs
        if (last < first)
            return new WaveformWindow(entry, haveEntry, Array.Empty<WaveformTransition>());

        int count = last - first + 1;
        if (maxPoints <= 0 || count <= maxPoints)
        {
            var slice = new List<WaveformTransition>(count);
            for (int i = first; i <= last; i++) slice.Add(t[i]);
            return new WaveformWindow(entry, haveEntry, slice);
        }

        // Bucket the visible span into ~maxPoints columns and keep at most four
        // representative samples per bucket (first, min, max, last).
        int buckets = Math.Max(1, maxPoints);
        var result = new List<WaveformTransition>(Math.Min(count, buckets * 4));
        int lastIdx = first - 1;
        void Emit(int idx) { if (idx > lastIdx) { result.Add(t[idx]); lastIdx = idx; } }

        int i2 = first;
        for (int b = 0; b < buckets && i2 <= last; b++)
        {
            long bucketEnd = BucketEnd(startFs, endFs, b, buckets);
            int bStart = i2;
            int bEnd = -1;
            int minIdx = -1, maxIdx = -1;
            while (i2 <= last && t[i2].TimeFs <= bucketEnd)
            {
                bEnd = i2;
                double? v = t[i2].Value;
                if (v.HasValue)
                {
                    if (minIdx < 0 || v.Value < (t[minIdx].Value ?? double.MaxValue)) minIdx = i2;
                    if (maxIdx < 0 || v.Value > (t[maxIdx].Value ?? double.MinValue)) maxIdx = i2;
                }
                i2++;
            }
            if (bEnd < 0) continue; // empty bucket
            Emit(bStart);
            if (minIdx >= 0 && maxIdx >= 0)
            {
                Emit(Math.Min(minIdx, maxIdx));
                Emit(Math.Max(minIdx, maxIdx));
            }
            Emit(bEnd);
        }
        return new WaveformWindow(entry, haveEntry, result);
    }

    /// <summary>
    /// Compatibility in ns (rule 34): <see cref="GetWindowFs"/> over the nanoseconds
    /// (<paramref name="startNs"/>, <paramref name="endNs"/>], each read at its end.
    /// </summary>
    public WaveformWindow GetWindow(long startNs, long endNs, int maxPoints)
        => GetWindowFs(WaveformData.EndOfNs(startNs), WaveformData.EndOfNs(endNs), maxPoints);

    /// <summary>The last instant of decimation bucket <paramref name="b"/> of <paramref name="buckets"/> over [start, end].</summary>
    private static long BucketEnd(long startFs, long endFs, int b, int buckets)
    {
        double span = Math.Max(1.0, (double)endFs - startFs);
        double at = startFs + (double)(b + 1) / buckets * span;
        return at >= long.MaxValue ? long.MaxValue : (long)at;
    }

    /// <summary>
    /// Streaming equivalent of the in-memory <see cref="GetWindowFs"/> for archive
    /// reads: <paramref name="points"/> are the transitions strictly after
    /// <paramref name="startFs"/> and at or before <paramref name="endFs"/>, in time
    /// order. Same output rules — all points when they fit in
    /// <paramref name="maxPoints"/>, else per bucket the first / min / max / last
    /// sample (first occurrence on ties), deduplicated, in time order — but holds
    /// only one bucket's state, so memory is O(maxPoints) however long the window.
    /// </summary>
    internal static WaveformWindow DecimateStream(WaveformTransition? entryAtOrBefore,
        IEnumerable<WaveformTransition> points, long startFs, long endFs, int maxPoints)
    {
        var buffered = new List<WaveformTransition>();
        using var e = points.GetEnumerator();
        bool more = e.MoveNext();

        // Entry level at the left edge. Without one, mirror GetWindowFs: report the
        // first known transition with HaveEntry=false.
        WaveformTransition entry = default;
        bool haveEntry = entryAtOrBefore.HasValue;
        if (haveEntry) entry = entryAtOrBefore!.Value;
        else if (more) entry = e.Current;

        // Phase 1: keep everything while it still fits (no decimation needed).
        while (more && (maxPoints <= 0 || buffered.Count <= maxPoints))
        {
            buffered.Add(e.Current);
            more = e.MoveNext();
        }
        if (!more && (maxPoints <= 0 || buffered.Count <= maxPoints))
            return new WaveformWindow(entry, haveEntry, buffered);

        // Phase 2: bucket mode over buffered + the rest of the stream.
        int buckets = Math.Max(1, maxPoints);
        var result = new List<WaveformTransition>(buckets * 4);

        int b = 0;
        long bEndFs = BucketEnd(startFs, endFs, 0, buckets);
        bool open = false;
        long seq = -1, lastEmitted = -1;
        WaveformTransition first = default, last = default, min = default, max = default;
        long firstSeq = 0, lastSeq = 0, minSeq = -1, maxSeq = -1;

        void Emit(long s, WaveformTransition t)
        {
            if (s > lastEmitted) { result.Add(t); lastEmitted = s; }
        }
        void Close()
        {
            if (!open) return;
            Emit(firstSeq, first);
            if (minSeq >= 0 && maxSeq >= 0)
            {
                if (minSeq <= maxSeq) { Emit(minSeq, min); Emit(maxSeq, max); }
                else                  { Emit(maxSeq, max); Emit(minSeq, min); }
            }
            Emit(lastSeq, last);
            open = false; minSeq = -1; maxSeq = -1;
        }
        void Feed(WaveformTransition t)
        {
            seq++;
            while (t.TimeFs > bEndFs && b < buckets - 1) { Close(); b++; bEndFs = BucketEnd(startFs, endFs, b, buckets); }
            if (!open) { open = true; first = t; firstSeq = seq; }
            last = t; lastSeq = seq;
            if (t.Value is double v)
            {
                if (minSeq < 0 || v < (min.Value ?? double.MaxValue)) { min = t; minSeq = seq; }
                if (maxSeq < 0 || v > (max.Value ?? double.MinValue)) { max = t; maxSeq = seq; }
            }
        }

        foreach (var t in buffered) Feed(t);
        while (more) { Feed(e.Current); more = e.MoveNext(); }
        Close();
        return new WaveformWindow(entry, haveEntry, result);
    }
}

/// <summary>
/// Read side of a long run's on-disk transition history (long-run Phase 2). Holds
/// the COMPLETE, already-collapsed transition list of one signal (same rules as
/// <see cref="WaveformData.FromSignalHistory"/>), served by time range.
/// <para>
/// The members in femtoseconds are the ones the viewer uses. The members in ns stay for
/// compatibility (UI2-B4, rule 34 of the handoff: existing tests implement this interface in
/// ns); the fs members default to them, which is exact for a history whose instants are whole
/// nanoseconds. An archive that holds sub-ns instants implements both.
/// </para>
/// </summary>
public interface ITransitionArchive
{
    /// <summary>The transition in effect at <paramref name="ns"/> (nearest at or before), or null.</summary>
    WaveformTransition? LastAtOrBefore(long ns);

    /// <summary>Transitions with <c>fromNs &lt;= TimeNs &lt;= toNs</c>, time-ascending, streamed.</summary>
    IEnumerable<WaveformTransition> ReadRange(long fromNs, long toNs);

    /// <summary>The transition in effect at the instant <paramref name="fs"/> (nearest at or before), or null.</summary>
    WaveformTransition? LastAtOrBeforeFs(long fs) => LastAtOrBefore(WaveformData.NsFloor(fs));

    /// <summary>Transitions with <c>fromFs &lt;= TimeFs &lt;= toFs</c>, time-ascending, streamed.</summary>
    IEnumerable<WaveformTransition> ReadRangeFs(long fromFs, long toFs)
        => ReadRange(WaveformData.NsCeiling(fromFs), WaveformData.NsFloor(toFs));

    /// <summary>Total number of archived transitions.</summary>
    long Count { get; }
}

/// <summary>
/// One bit of a bus archive, for the viewer's per-bit expansion of long runs: maps
/// each bus transition's <see cref="WaveformTransition.Bits"/> character at
/// <c>pos</c> (MSB-first) to 1 / 0 / unknown and keeps only real changes — the same
/// rule as the in-memory expansion in <c>WaveformViewer.BitSignalsFor</c>.
/// </summary>
public sealed class BitSliceArchive : ITransitionArchive
{
    private readonly ITransitionArchive _bus;
    private readonly int _pos;

    /// <summary>Wraps <paramref name="bus"/> exposing only bit index <paramref name="pos"/>.</summary>
    public BitSliceArchive(ITransitionArchive bus, int pos)
    {
        _bus = bus;
        _pos = pos;
    }

    /// <inheritdoc />
    public long Count => _bus.Count;

    private double? Bit(in WaveformTransition t)
    {
        var s = t.Bits;
        if (s == null || _pos >= s.Length) return null;
        char c = s[_pos];
        return c == '1' ? 1.0 : c == '0' ? 0.0 : null; // U/Z/X → unknown
    }

    /// <inheritdoc />
    public WaveformTransition? LastAtOrBeforeFs(long fs)
        => _bus.LastAtOrBeforeFs(fs) is { } t ? WaveformTransition.AtFs(t.TimeFs, Bit(t), null) : null;

    /// <inheritdoc />
    public IEnumerable<WaveformTransition> ReadRangeFs(long fromFs, long toFs)
    {
        double? prev = double.NaN; // sentinel → first sample emits unless the level is unchanged
        if (fromFs > long.MinValue && _bus.LastAtOrBeforeFs(fromFs - 1) is { } before)
            prev = Bit(before);
        foreach (var t in _bus.ReadRangeFs(fromFs, toFs))
        {
            var v = Bit(t);
            if (Equals(v, prev)) continue;
            prev = v;
            yield return WaveformTransition.AtFs(t.TimeFs, v, null);
        }
    }

    /// <inheritdoc />
    public WaveformTransition? LastAtOrBefore(long ns) => LastAtOrBeforeFs(WaveformData.EndOfNs(ns));

    /// <inheritdoc />
    public IEnumerable<WaveformTransition> ReadRange(long fromNs, long toNs)
        => ReadRangeFs(WaveformData.StartOfNs(fromNs), WaveformData.EndOfNs(toNs));
}

/// <summary>
/// Incremental form of <see cref="WaveformData.FromSignalHistory"/>'s per-signal
/// collapse: feed raw (moment, value, line) samples in time order; samples at the
/// same instant (the deltas of one femtosecond) replace the pending transition (last write wins), a
/// value equal to the previous one is skipped. A transition becomes FINAL — and is
/// returned — only once a later instant produces a new one; <see cref="Flush"/>
/// releases the last pending one. Used by the trace store so archived history is
/// exactly what the in-memory builder would have produced.
/// </summary>
public sealed class WaveformTransitionCollapser
{
    private readonly string _dataType;
    private readonly int _bitWidth;
    private bool _hasPending;
    private WaveformTransition _pending;
    private double? _prevVal;
    private string? _prevLbl;

    /// <summary>Creates a collapser for one signal.</summary>
    public WaveformTransitionCollapser(string dataType, int bitWidth)
    {
        _dataType = dataType;
        _bitWidth = bitWidth;
    }

    /// <summary>
    /// Feeds one raw sample. Returns true (with <paramref name="finalized"/>) when
    /// the previously pending transition became final.
    /// </summary>
    public bool Add(SimTime time, object? value, int sourceLine, out WaveformTransition finalized)
    {
        finalized = default;
        long fs = WaveformData.FsOf(time.Fs);
        double? val = WaveformData.ChartValue(value, _dataType, _bitWidth);
        string? lbl = (_dataType != "std_logic" && value != null)
            ? WaveformData.DisplayLabel(value, _dataType, _bitWidth)
            : null;
        string? bits = _dataType is "std_logic_vector" or "std_logic" ? value?.ToString() : null;

        if (_hasPending && _pending.TimeFs == fs)
        {
            _pending = WaveformTransition.AtFs(fs, val, lbl, sourceLine, bits);
            _prevVal = val; _prevLbl = lbl;
            return false;
        }
        if (_hasPending && Equals(val, _prevVal) && string.Equals(lbl, _prevLbl, StringComparison.Ordinal))
            return false;

        bool released = _hasPending;
        if (released) finalized = _pending;
        _pending = WaveformTransition.AtFs(fs, val, lbl, sourceLine, bits);
        _hasPending = true;
        _prevVal = val; _prevLbl = lbl;
        return released;
    }

    /// <summary>Releases the last pending transition (end of stream).</summary>
    public bool Flush(out WaveformTransition last)
    {
        last = _pending;
        bool had = _hasPending;
        _hasPending = false;
        return had;
    }
}

/// <summary>
/// A decimated slice of a signal's transitions for one viewport window, as
/// produced by <see cref="WaveformSignal.GetWindow"/>. <see cref="Entry"/> is
/// the level at the left edge (valid only when <see cref="HaveEntry"/> is true);
/// <see cref="Points"/> are the in-window transitions to draw, time-ascending.
/// </summary>
public readonly record struct WaveformWindow(
    WaveformTransition Entry,
    bool HaveEntry,
    IReadOnlyList<WaveformTransition> Points);

/// <summary>
/// A single step-function transition: at <see cref="TimeFs"/> the signal
/// becomes <see cref="Value"/>. For multi-bit signals we also carry the
/// human-readable formatted label (hex / decimal) so the SVG can stamp it
/// inside the plateau.
/// <para>
/// <see cref="Bits"/> is a display-only mirror of the raw per-bit string
/// ("0","1","U","Z","X",..., MSB-first), populated only for
/// <c>std_logic_vector</c> signals (<c>null</c> for std_logic / integer).
/// It lets the viewer expand a bus into one wave per bit while preserving the
/// undefined states (U/Z/X) that the aggregated <see cref="Value"/> collapses
/// away. It is storage for visualization, not simulation state: nothing in the
/// value/label/export path reads it, so the VCD/CSV output is unaffected.
/// </para>
/// <para>
/// Time is kept in femtoseconds since UI2-B4. The constructor and <see cref="TimeNs"/> in ns stay
/// for compatibility (rule 34 of the handoff: existing tests build transitions in ns); new code
/// uses <see cref="AtFs"/>. JSON (<see cref="WaveformTransitionJsonConverter"/>) writes <c>TimeFs</c> and also
/// <c>TimeNs</c>, the nanosecond that holds it, so a version before UI2-B4 still reads a run saved now (rule 36);
/// on reading, <c>TimeFs</c> wins and <c>TimeNs</c> counts only for runs saved before.
/// </para>
/// </summary>
[JsonConverter(typeof(WaveformTransitionJsonConverter))]
public readonly record struct WaveformTransition
{
    /// <summary>Compatibility in ns (rule 34): a transition at the start of nanosecond <paramref name="timeNs"/>.</summary>
    public WaveformTransition(long timeNs, double? value, string? label, int sourceLine = 0, string? bits = null)
        : this() => (TimeFs, Value, Label, SourceLine, Bits) = (WaveformData.StartOfNs(timeNs), value, label, sourceLine, bits);

    /// <summary>A transition at the instant <paramref name="fs"/>, in femtoseconds.</summary>
    public static WaveformTransition AtFs(long fs, double? value, string? label, int sourceLine = 0, string? bits = null)
        => new() { TimeFs = fs, Value = value, Label = label, SourceLine = sourceLine, Bits = bits };

    /// <summary>The instant of the transition, in femtoseconds.</summary>
    public long TimeFs { get; init; }

    /// <summary>The nanosecond that contains <see cref="TimeFs"/> (rounded down); kept for compatibility (rule 34).</summary>
    [JsonIgnore]
    public long TimeNs => WaveformData.NsFloor(TimeFs);

    /// <summary>The chart value (0/1, the integer or the vector as a number), or null when it has none.</summary>
    public double? Value { get; init; }

    /// <summary>The label shown in the plateau (hex, decimal or the literal), or null.</summary>
    public string? Label { get; init; }

    /// <summary>The source line of the assignment that made the transition (0 when unknown).</summary>
    public int SourceLine { get; init; }

    /// <summary>The raw per-bit string of a <c>std_logic</c>/<c>std_logic_vector</c>, MSB-first, or null.</summary>
    public string? Bits { get; init; }

}

/// <summary>
/// The stored form of a <see cref="WaveformTransition"/> in a saved run (<c>SimulationSnapshot.WaveformJson</c>):
/// <c>TimeFs</c>, <c>TimeNs</c>, <c>Value</c>, <c>Label</c>, <c>SourceLine</c>, <c>Bits</c>. <c>TimeNs</c> is written
/// for the versions that read only it (rule 36, decision of 2026-12-12) and read only when <c>TimeFs</c> is
/// missing (runs saved before UI2-B4), in whatever order the properties come. Unknown properties are skipped.
/// </summary>
public sealed class WaveformTransitionJsonConverter : JsonConverter<WaveformTransition>
{
    public override WaveformTransition Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
    {
        if (reader.TokenType != System.Text.Json.JsonTokenType.StartObject)
            throw new System.Text.Json.JsonException($"a waveform transition should be a JSON object, not {reader.TokenType}");
        long? fs = null, ns = null;
        double? value = null;
        string? label = null, bits = null;
        int line = 0;
        var cmp = options.PropertyNameCaseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        while (reader.Read() && reader.TokenType != System.Text.Json.JsonTokenType.EndObject)
        {
            string name = reader.GetString() ?? string.Empty;
            reader.Read();
            bool isNull = reader.TokenType == System.Text.Json.JsonTokenType.Null;
            if (Is(name, nameof(WaveformTransition.TimeFs), options, cmp)) fs = isNull ? null : reader.GetInt64();
            else if (Is(name, nameof(WaveformTransition.TimeNs), options, cmp)) ns = isNull ? null : reader.GetInt64();
            else if (Is(name, nameof(WaveformTransition.Value), options, cmp)) value = isNull ? null : reader.GetDouble();
            else if (Is(name, nameof(WaveformTransition.Label), options, cmp)) label = isNull ? null : reader.GetString();
            else if (Is(name, nameof(WaveformTransition.SourceLine), options, cmp)) line = isNull ? 0 : reader.GetInt32();
            else if (Is(name, nameof(WaveformTransition.Bits), options, cmp)) bits = isNull ? null : reader.GetString();
            else reader.Skip();
        }
        long timeFs = fs ?? (ns is { } n ? WaveformData.StartOfNs(n) : 0);
        return WaveformTransition.AtFs(timeFs, value, label, line, bits);
    }

    public override void Write(System.Text.Json.Utf8JsonWriter writer, WaveformTransition t, System.Text.Json.JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(Name(nameof(WaveformTransition.TimeFs), options), t.TimeFs);
        writer.WriteNumber(Name(nameof(WaveformTransition.TimeNs), options), t.TimeNs);
        if (t.Value is { } v) writer.WriteNumber(Name(nameof(WaveformTransition.Value), options), v);
        else writer.WriteNull(Name(nameof(WaveformTransition.Value), options));
        writer.WriteString(Name(nameof(WaveformTransition.Label), options), t.Label);
        writer.WriteNumber(Name(nameof(WaveformTransition.SourceLine), options), t.SourceLine);
        writer.WriteString(Name(nameof(WaveformTransition.Bits), options), t.Bits);
        writer.WriteEndObject();
    }

    private static string Name(string property, System.Text.Json.JsonSerializerOptions options) =>
        options.PropertyNamingPolicy?.ConvertName(property) ?? property;

    private static bool Is(string json, string property, System.Text.Json.JsonSerializerOptions options, StringComparison cmp) =>
        string.Equals(json, Name(property, options), cmp);
}
