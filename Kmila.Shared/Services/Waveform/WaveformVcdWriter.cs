using System.Globalization;
using System.Text;
using Interpreter.Engine;
using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Waveform;

/// <summary>
/// The waveform viewer's VCD (UI queue P20). A run whose engine history is at hand, all of it in memory, is exported by the
/// engine itself (<see cref="SignalHistory.ExportToVcd"/>): GHDL's hierarchy of scopes, the same file as <c>kmila sim</c>.
/// A stored run, a lesson's, or a long run partly sent to disk exist only as <see cref="WaveformData"/>: they are written
/// flat from the transitions the viewer draws, in femtoseconds, with GHDL's kinds (<c>reg</c> named with its declared range,
/// <c>integer 32</c>) and the engine's unit, identifiers and value text (<see cref="VcdFormat"/>, M4/P9).
/// </summary>
public static class WaveformVcdWriter
{
    /// <summary>The VCD of <paramref name="data"/>'s signals but <paramref name="hidden"/>, dated <paramref name="date"/> when written here.</summary>
    public static string Export(WaveformData data, IReadOnlySet<string> hidden, DateTime date)
    {
        var shown = data.Signals.Where(s => !hidden.Contains(s.Name)).ToList();
        if (data.Run is { } run && data.Signals.All(s => s.Archive is null))
        {
            // The engine keeps a whole signal: a record's field rows (`p.lo`) name their record (`p`).
            var only = hidden.Count == 0 ? null : shown.Select(s => s.Name.Split('.')[0]).Distinct(StringComparer.Ordinal).ToList();
            return run.History.ExportToVcd(run.Module, only);
        }
        return Build(shown, date);
    }

    /// <summary>The VCD of <paramref name="signals"/>, dated <paramref name="date"/>.</summary>
    public static string Build(IReadOnlyList<WaveformSignal> signals, DateTime date)
    {
        var ids = new Dictionary<string, string>();
        for (int i = 0; i < signals.Count; i++) ids[signals[i].Name] = VcdFormat.Id(i);

        // Merge every signal's transitions into one time-sorted stream (instants in fs).
        // AllTransitions: the complete run (on-disk archive) for long runs, the in-memory list otherwise.
        var stream = new SortedDictionary<long, List<(string Id, string Value)>>();
        foreach (var signal in signals)
        {
            foreach (var t in signal.AllTransitions())
            {
                if (!stream.TryGetValue(t.TimeFs, out var list)) stream[t.TimeFs] = list = new();
                list.Add((ids[signal.Name], VcdValue(t, signal)));
            }
        }

        var (unit, fsPerUnit) = VcdFormat.Timescale(stream.Keys.Select(fs => (ulong)fs));

        var sb = new StringBuilder();
        sb.AppendLine("$date ").AppendLine(CultureInfo.InvariantCulture, $"  {date:yyyy-MM-dd HH:mm:ss}").AppendLine("$end");
        sb.AppendLine("$version ").AppendLine("  Kmila-9s waveform exporter").AppendLine("$end");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$timescale {unit} $end");
        sb.AppendLine("$scope module top $end");
        foreach (var signal in signals)
        {
            if (signal.IsInteger) sb.AppendLine(CultureInfo.InvariantCulture, $"$var integer 32 {ids[signal.Name]} {signal.Name} $end");
            else sb.AppendLine(CultureInfo.InvariantCulture, $"$var reg {signal.BitWidth} {ids[signal.Name]} {signal.Name}{signal.VcdRange} $end");
        }
        sb.AppendLine("$upscope $end");
        sb.AppendLine("$enddefinitions $end");

        foreach (var kv in stream)
        {
            sb.Append('#').AppendLine(((ulong)kv.Key / fsPerUnit).ToString(CultureInfo.InvariantCulture));
            foreach (var (id, value) in kv.Value)
                sb.Append(value).AppendLine(id);
        }
        return sb.ToString();
    }

    // An integer row is dumped as GHDL dumps one: `integer 32`, its value in binary.

    /// <summary>
    /// The value as VCD writes it (<see cref="VcdFormat.Bits(string?, int, Interpreter.Ir.IrLogicSystem?)"/>, the engine's rule, in its canonical form: a history read from a dump carries no logic system (v3.3.3 N5)): one character for one
    /// bit, else <c>b</c>, the bits and a space; metavalues kept (U, X, Z, W, L, H, -).
    /// </summary>
    private static string VcdValue(WaveformTransition t, WaveformSignal s)
    {
        if (s.IsInteger) return t.Value is { } n ? VcdFormat.Integer((long)n) : VcdFormat.Bits((string?)null, 32, logic: null);
        int w = Math.Max(1, s.BitWidth);
        // An enumeration is written as its literal's position, as the engine's VCD does; no value is X (VcdFormat.Bits).
        string? bits = s.IsEnum ? (s.LiteralPosition(t.Label) is >= 0 and var at ? Convert.ToString(at, 2).PadLeft(w, '0') : null)
            : w == 1 ? WaveBits.Level(t)
            : WaveBits.ResolveBits(t, s) is { Length: > 0 } raw ? raw
            : t.Value.HasValue ? Convert.ToString((long)t.Value.Value, 2).PadLeft(w, '0')
            : null;
        return VcdFormat.Bits(bits, w, logic: null);
    }
}
