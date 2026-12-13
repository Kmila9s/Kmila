namespace Kmila.Shared.Services.Ui;

/// <summary>How much of the interface is shown.</summary>
public enum UiMode
{
    /// <summary>The bare minimum: code, Simulate, port waves and inline problems. Everyone starts here.</summary>
    Simple,

    /// <summary>The full studio: design tree, inspector, circuit, runs, problems, output and the Visual editor's expert options.</summary>
    Advanced,
}

/// <summary>
/// The one Simple/Advanced switch of the app (UI1). It replaces the Visual editor's old
/// «advanced mode» (the <c>kmila-advanced-mode</c> key and the setting <c>KMILA_ADVANCED_MODE</c>):
/// the same flag now also decides what the shell, the editor and the lessons show. It is stored
/// on the device under a new key, so everyone, existing users included, starts in
/// <see cref="UiMode.Simple"/>. CSS reads it from <c>data-mode</c> on &lt;html&gt;
/// (<c>.adv-only</c>, <c>.simple-only</c>); components read <see cref="IsAdvanced"/>.
/// </summary>
public sealed class UiModeState(UserPreferences prefs, SafeJs js)
{
    private bool _initialized;

    /// <summary>The current mode.</summary>
    public UiMode Mode { get; private set; } = UiMode.Simple;

    /// <summary>True in <see cref="UiMode.Advanced"/>.</summary>
    public bool IsAdvanced => Mode == UiMode.Advanced;

    /// <summary>Raised after the mode changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the stored mode and removes the keys of retired UI. Idempotent; call after the first render.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        await prefs.RemoveRetiredAsync();
        var stored = await prefs.GetAsync(PrefKey.Mode);
        Mode = stored == "advanced" ? UiMode.Advanced : UiMode.Simple;
        await js.TryInvokeVoidAsync("kmilaUi.mode.apply", Wire(Mode));
        Changed?.Invoke();
    }

    /// <summary>Applies and stores <paramref name="mode"/>.</summary>
    public async Task SetAsync(UiMode mode)
    {
        if (mode == Mode && _initialized) return;
        Mode = mode;
        await prefs.SetAsync(PrefKey.Mode, Wire(mode));
        await js.TryInvokeVoidAsync("kmilaUi.mode.apply", Wire(mode));
        Changed?.Invoke();
    }

    /// <summary>Switches between the two modes.</summary>
    public Task ToggleAsync() => SetAsync(IsAdvanced ? UiMode.Simple : UiMode.Advanced);

    private static string Wire(UiMode m) => m == UiMode.Advanced ? "advanced" : "simple";
}
