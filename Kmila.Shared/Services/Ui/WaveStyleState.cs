using Kmila.Shared.Services.Waveform;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// How the waveforms are drawn, Kmila's style or the classic one (UI1-D3). One choice per person and
/// device: the waveform viewer's toolbar and Settings › Appearance change the same value, and the
/// exported image follows it. Kmila's style is the default.
/// </summary>
public sealed class WaveStyleState(UserPreferences prefs)
{
    private bool _initialized;

    /// <summary>The current style.</summary>
    public WaveStyle Style { get; private set; } = WaveStyle.Kmila;

    /// <summary>Raised after the style changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the stored style. Idempotent; call after the first render.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        var stored = await prefs.GetAsync(PrefKey.WaveStyle);
        var style = stored == Wire(WaveStyle.Classic) ? WaveStyle.Classic : WaveStyle.Kmila;
        if (style == Style) return;
        Style = style;
        Changed?.Invoke();
    }

    /// <summary>Applies and stores <paramref name="style"/>.</summary>
    public async Task SetAsync(WaveStyle style)
    {
        _initialized = true;
        if (style == Style) return;
        Style = style;
        await prefs.SetAsync(PrefKey.WaveStyle, Wire(style));
        Changed?.Invoke();
    }

    private static string Wire(WaveStyle s) => s == WaveStyle.Classic ? "classic" : "kmila";
}
