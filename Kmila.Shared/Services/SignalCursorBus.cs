namespace Kmila.Shared.Services;

/// <summary>
/// Cross-component bus that ties the schematic's Debug-mode cursor to
/// the waveform viewer. Either side can publish a cursor instant or a
/// selected-net id; the other re-renders accordingly. Singleton-scoped
/// so every Editor pane sees the same cursor.
/// </summary>
/// <remarks>
/// The bus is intentionally thin — no value lookup happens here. The
/// schematic asks the active <c>WaveformData</c> for the value of a
/// given net at <see cref="CursorFs"/> when it needs to colour a
/// wire, and the waveform viewer reacts to <see cref="SelectedNet"/>
/// by scrolling its row into view. Keeping the bus value-free means
/// it has no dependency on simulation history at all.
/// </remarks>
public class SignalCursorBus
{
    /// <summary>
    /// Current cursor position: the simulated instant, in femtoseconds. Driven by
    /// the waveform viewer when the user clicks/scrubs; consumed by the
    /// schematic in Debug mode.
    /// </summary>
    public ulong CursorFs { get; private set; }

    /// <summary>
    /// Currently-highlighted net by name (matches signal name in the
    /// waveform). Set by clicking a wire in the schematic; consumed by
    /// the waveform viewer to highlight the corresponding row.
    /// </summary>
    public string? SelectedNet { get; private set; }

    /// <summary>Fires when either <see cref="CursorFs"/> or <see cref="SelectedNet"/> changes.</summary>
    public event Action? OnChange;

    /// <summary>
    /// Invokes every subscriber independently so a single disposed/throwing
    /// handler can't abort the chain and starve the later subscribers. This is
    /// why the waveform value column used to refresh only on scroll: a stale
    /// subscriber threw inside the plain <c>OnChange?.Invoke()</c>, so the live
    /// viewer's handler (registered after it) never ran on a cursor hover.
    /// </summary>
    private void RaiseChange()
    {
        var handlers = OnChange;
        if (handlers is null) return;
        foreach (var d in handlers.GetInvocationList())
        {
            try { ((Action)d).Invoke(); }
            catch (Exception ex)
            {
                // One bad subscriber must not block the others; it is reported with its handler.
                System.Diagnostics.Trace.TraceWarning($"[SignalCursorBus] the cursor subscriber {d.Method.DeclaringType?.Name}.{d.Method.Name} failed: {ex}");
            }
        }
    }

    /// <summary>
    /// Publishes a new cursor instant. No-op (and no event) when the value matches
    /// the current state, so callers can call this idempotently from animation
    /// frames without producing render storms.
    /// </summary>
    /// <param name="fs">The simulated instant (fs) to position the cursor at.</param>
    public void SetCursorFs(ulong fs)
    {
        if (fs == CursorFs) return;
        CursorFs = fs;
        RaiseChange();
    }

    /// <summary>
    /// Publishes a new selected-net name (or <c>null</c> to deselect). No-op when
    /// the name is unchanged.
    /// </summary>
    /// <param name="netName">Net/signal name to highlight; <c>null</c> clears.</param>
    public void SetSelectedNet(string? netName)
    {
        if (string.Equals(SelectedNet, netName, StringComparison.Ordinal)) return;
        SelectedNet = netName;
        RaiseChange();
    }

    /// <summary>
    /// Resets both cursor and selection to their initial state. No-op (and no
    /// event) when both are already cleared.
    /// </summary>
    public void Clear()
    {
        if (CursorFs == 0 && SelectedNet == null) return;
        CursorFs = 0;
        SelectedNet = null;
        RaiseChange();
    }
}
