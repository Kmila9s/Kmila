using System.Globalization;
using System.Text;
using Interpreter.Engine;
using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Waveform;

/// <summary>
/// The waveform viewer's VCD: written from the transitions it draws, in femtoseconds, with the
/// engine's choice of unit and column identifiers (<see cref="VcdFormat"/>: <c>1ps</c> when every instant is a whole
/// picosecond, else <c>1fs</c>; G103).
/// <para>
/// It is not the engine's <c>SignalHistory.ExportToVcd</c>: a saved run, the part of a long run
/// already sent to disk and a lesson's run exist only as <see cref="WaveformData"/>, and the
/// engine's export only has the run it is simulating. Both take the unit and the identifiers from
/// <see cref="VcdFormat"/> (M4/P9), so for the same signals they give the same file.
/// </para>
/// </summary>
public static class WaveformVcdWriter
{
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
            sb.AppendLine(CultureInfo.InvariantCulture, $"$var wire {signal.BitWidth} {ids[signal.Name]} {signal.Name} $end");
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

    /// <summary>
    /// The value as VCD writes it (<see cref="VcdFormat.Bits(string?, int)"/>, the engine's rule): one character for one
    /// bit, else <c>b</c>, the bits and a space; metavalues kept (U, X, Z, W, L, H, -).
    /// </summary>
    private static string VcdValue(WaveformTransition t, WaveformSignal s)
    {
        int w = Math.Max(1, s.BitWidth);
        string unknown = new('X', w);
        // An enumeration is written as its literal's position, as the engine's VCD does.
        string bits = s.IsEnum ? (s.LiteralPosition(t.Label) is >= 0 and var at ? Convert.ToString(at, 2).PadLeft(w, '0') : unknown)
            : w == 1 ? WaveBits.Level(t)
            : WaveBits.ResolveBits(t, s) is { Length: > 0 } raw ? raw
            : t.Value.HasValue ? Convert.ToString((long)t.Value.Value, 2).PadLeft(w, '0')
            : unknown;
        return VcdFormat.Bits(bits, w);
    }
}
