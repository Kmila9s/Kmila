using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Waveform;

/// <summary>
/// The stretch of a run a miniature shows (Inicio's WavePreview, UI2-E4): the whole run when it reads well
/// end to end, else its last stretch, short enough that no row changes more than <see cref="MaxChanges"/>
/// times in it. The end is where every row is known: a saved run keeps the tail of a long run.
/// </summary>
public static class PreviewWindow
{
    /// <summary>The most changes a row shows across the miniature (about 16 px apart in its 400 px).</summary>
    public const int MaxChanges = 24;

    /// <summary>
    /// The window, from <c>StartFs</c> to <paramref name="endFs"/>, for <paramref name="rows"/>. A row with more than
    /// <paramref name="maxChanges"/> changes sets the start at its <paramref name="maxChanges"/>-th change from the
    /// end; the latest of those starts wins. A busy row's first kept change may not be the run's first (the tail of
    /// a long run), and its <paramref name="maxChanges"/>-th from the end is never before it, so every row is known
    /// across the window. StartFs is 0 when no row is that busy: the whole run.
    /// </summary>
    public static (long StartFs, long EndFs) For(IEnumerable<WaveformSignal> rows, long endFs, int maxChanges = MaxChanges)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChanges, 1);
        long start = 0;
        foreach (var row in rows)
        {
            var t = row.Transitions;
            if (t.Count > maxChanges) start = Math.Max(start, t[^maxChanges].TimeFs);
        }
        return (Math.Clamp(start, 0, Math.Max(0, endFs)), endFs);
    }
}
