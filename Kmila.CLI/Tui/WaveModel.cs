using Kmila.Shared.Services.Vcd;

namespace Kmila.CLI.Tui;

/// <summary>
/// A terminal-friendly waveform model. Both TUI data sources funnel through
/// this one shape: a live simulation (its engine VCD) and an opened
/// <c>.vcd</c> file are read by the shared <see cref="VcdReader"/> and adapted
/// here (<see cref="FromVcd"/>), so the renderer only ever deals with one
/// thing. Times are kept in femtoseconds (VCD's finest unit) and converted to
/// ns only for display.
/// </summary>
public sealed class WaveModel
{
    /// <summary>Signals in display order.</summary>
    public List<WaveSignal> Signals { get; } = new();

    /// <summary>Last transition time across all signals, in femtoseconds.</summary>
    public long MaxTimeFs { get; set; }

    /// <summary>Module name from the VCD scope, if any.</summary>
    public string Module { get; set; } = "";

    /// <summary>How the dump's signal names compare (G45): the reader's rule for the file.</summary>
    public Interpreter.Ir.IrNames Names { get; set; } = Interpreter.Ir.IrNames.CaseInsensitive;

    /// <summary>Femtoseconds per nanosecond (the engine's constant).</summary>
    public const long FsPerNs = Interpreter.Ir.IrTime.FsPerNs;

    /// <summary>True when there are no signals to show.</summary>
    public bool IsEmpty => Signals.Count == 0;

    // The dump's own lookups (VcdDocument.ByPath / ByName), resolved to this model's tracks.
    private Dictionary<string, WaveSignal> _byPath = [];
    private Dictionary<string, WaveSignal> _byName = [];

    /// <summary>
    /// The track a user names (<c>kmila sim --assert</c>, v3.3.3 M17): by its path below the module without the range
    /// (<c>cout</c>, <c>a0.f2.s</c>), else by its leaf name (the shallowest declaration, as <see cref="VcdDocument.ByName"/>),
    /// else as shown (<c>cout[7:0]</c>); null when none. Since v3.3.2 C a track's <see cref="WaveSignal.Name"/> carries the
    /// declared range, so comparing the bare name against it no longer matched.
    /// </summary>
    public WaveSignal? Find(string name) =>
        _byPath.TryGetValue(name, out var byPath) ? byPath
        : _byName.TryGetValue(name, out var byName) ? byName
        : Signals.FirstOrDefault(s => Names.Same(s.Name, name));

    /// <summary>
    /// Adapts VCD text for the renderer: every variable in declaration order
    /// under its path and display name, scalars in lower case, and repeated values
    /// collapsed (a later change at the same instant replaces the earlier one).
    /// </summary>
    public static WaveModel FromVcd(string vcd)
    {
        var doc = VcdReader.Parse(vcd);
        var model = new WaveModel { Module = doc.Module, Names = doc.Names };
        var tracks = new Dictionary<VcdSignal, WaveSignal>(ReferenceEqualityComparer.Instance);
        foreach (var s in doc.Signals)
        {
            // The path inside the module (v3.3.2 C): `a0.c[3:0]` and the module's own `c[3:0]` are two signals.
            var track = new WaveSignal { Name = s.DisplayPath, Width = s.Width };
            foreach (var c in s.Transitions)
                Append(track, c.TimeFs, Display(c.Value, s.Width));
            model.Signals.Add(track);
            tracks[s] = track;
            if (track.Transitions.Count > 0) model.MaxTimeFs = Math.Max(model.MaxTimeFs, track.Transitions[^1].TimeFs);
        }
        model.Index(doc, tracks);
        return model;
    }

    private void Index(VcdDocument doc, Dictionary<VcdSignal, WaveSignal> tracks)
    {
        _byPath = new Dictionary<string, WaveSignal>(doc.ByPath.Comparer);
        _byName = new Dictionary<string, WaveSignal>(doc.ByName.Comparer);
        foreach (var (path, signal) in doc.ByPath)
            if (tracks.TryGetValue(signal, out var track)) _byPath.Add(path, track);
        foreach (var (leaf, signal) in doc.ByName)
            if (tracks.TryGetValue(signal, out var track)) _byName.Add(leaf, track);
    }

    /// <summary>How the terminal shows a value: scalars in lower case (<c>x</c>, <c>z</c>, <c>u</c>), buses as written.</summary>
    public static string Display(string value, int width) => width == 1 ? value.ToLowerInvariant() : value;

    private static void Append(WaveSignal sig, long fs, string value)
    {
        if (sig.Transitions.Count > 0)
        {
            var last = sig.Transitions[^1];
            if (last.Value == value) return;
            if (last.TimeFs == fs) { sig.Transitions[^1] = new WaveTransition(fs, value); return; }
        }
        sig.Transitions.Add(new WaveTransition(fs, value));
    }
}

/// <summary>One signal track: a name, a width (&gt;1 ⇒ bus), and its value-change list.</summary>
public sealed class WaveSignal
{
    /// <summary>Display name (leaf of any hierarchical VCD name).</summary>
    public required string Name { get; init; }
    /// <summary>Bit width; 1 for a scalar wire, &gt;1 for a bus.</summary>
    public int Width { get; init; } = 1;

    /// <summary>True for multi-bit buses (drawn as labelled value segments).</summary>
    public bool IsBus => Width > 1;

    /// <summary>Time-ascending value changes. Value is a scalar char
    /// ("0"/"1"/"x"/"z") for a wire, or a bit string for a bus.</summary>
    public List<WaveTransition> Transitions { get; } = new();

    /// <summary>Returns the value in effect at time <paramref name="fs"/> (last change at or before it), or null before the first.</summary>
    public string? ValueAtFs(long fs)
    {
        if (Transitions.Count == 0) return null;
        // Binary search for the last transition with TimeFs <= fs.
        int lo = 0, hi = Transitions.Count - 1, found = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (Transitions[mid].TimeFs <= fs) { found = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return found >= 0 ? Transitions[found].Value : null;
    }
}

/// <summary>A single value change at a point in time.</summary>
/// <param name="TimeFs">Absolute time in femtoseconds.</param>
/// <param name="Value">Scalar char or bus bit string.</param>
public readonly record struct WaveTransition(long TimeFs, string Value);
