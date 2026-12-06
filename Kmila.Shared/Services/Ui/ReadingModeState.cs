namespace Kmila.Shared.Services.Ui;

/// <summary>
/// The lessons' optional reading mode (UI1-G). By default a lesson's text uses the whole width of
/// the page; in reading mode the text, its sources and its footer sit in one centred column of
/// <c>var(--read-w)</c>. One choice per person and device: the switch in the lesson's bar and the
/// one in Settings › Appearance change the same value. CSS reads it from <c>data-reading</c> on
/// &lt;html&gt;, set before the first paint by kmila-shared-head.js.
/// </summary>
public sealed class ReadingModeState(UserPreferences prefs, SafeJs js)
{
    private bool _initialized;

    /// <summary>True while the reading column is on.</summary>
    public bool On { get; private set; }

    /// <summary>Raised after the mode changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the stored choice. Idempotent; call after the first render.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        var on = await prefs.GetAsync(PrefKey.Reading) == "on";
        if (on == On) return;
        On = on;
        Changed?.Invoke();
    }

    /// <summary>Applies and stores <paramref name="on"/>.</summary>
    public async Task SetAsync(bool on)
    {
        _initialized = true;
        if (on == On) return;
        On = on;
        await prefs.SetAsync(PrefKey.Reading, on ? "on" : "off");
        await js.TryInvokeVoidAsync("kmilaUi.reading.apply", on);
        Changed?.Invoke();
    }
}
