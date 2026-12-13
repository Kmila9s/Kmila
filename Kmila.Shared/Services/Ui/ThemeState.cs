using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Microsoft.JSInterop;

namespace Kmila.Shared.Services.Ui;

/// <summary>The theme the user picked. <see cref="Auto"/> follows the operating system.</summary>
public enum ThemeChoice { Dark, Light, Auto }

/// <summary>One theme as the pickers show it: its label key and icon.</summary>
public sealed record ThemeOption(ThemeChoice Choice, string LabelKey, BlazorBootstrap.IconName Icon);

/// <summary>
/// The app's theme (UI1): the single place that applies it. It sets <c>data-bs-theme</c> on
/// &lt;html&gt; (tokens.css and Bootstrap follow), keeps every Monaco editor on the Kmila themes
/// built from the same tokens (<c>kmila-dark</c>/<c>kmila-light</c>), persists the choice and,
/// in <see cref="ThemeChoice.Auto"/>, follows the system while the app is open. New users start
/// in <see cref="ThemeChoice.Dark"/>, the theme «B · Estudio» was designed in.
/// The device copy (localStorage, read by the boot script before the first paint) is the source
/// of truth; the settings copy (<see cref="AppSettings.KEY_THEME"/>) is the fallback when the
/// WebView's storage was cleared, as ProfileMenu and KmilaThemeSwitcher did before UI1.
/// </summary>
public sealed class ThemeState(UserPreferences prefs, ApplicationDbContext db, SafeJs js) : IDisposable
{
    private DotNetObjectReference<ThemeState>? _self;
    private bool _initialized;

    /// <summary>What the user picked.</summary>
    public ThemeChoice Choice { get; private set; } = ThemeChoice.Dark;

    /// <summary>The theme on screen: <c>dark</c> or <c>light</c> (Auto resolved).</summary>
    public string Resolved { get; private set; } = "dark";

    /// <summary>Raised after the choice or the resolved theme changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the stored choice and starts following the system. Idempotent; call after the first render.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        // Settings reads log their own failure and never throw (ApplicationDbContext).
        Choice = Parse(await prefs.GetAsync(PrefKey.Theme) ?? await db.GetSettingAsync(AppSettings.KEY_THEME));
        Resolved = await js.TryInvokeAsync<string>("kmilaUi.theme.apply", Wire(Choice)) ?? Resolved;
        _self = DotNetObjectReference.Create(this);
        await js.TryInvokeVoidAsync("kmilaUi.theme.watch", _self);
        Changed?.Invoke();
    }

    /// <summary>Applies and stores <paramref name="choice"/>.</summary>
    public async Task SetAsync(ThemeChoice choice)
    {
        Choice = choice;
        await prefs.SetAsync(PrefKey.Theme, Wire(choice));
        await db.SetSettingAsync(AppSettings.KEY_THEME, Wire(choice));
        Resolved = await js.TryInvokeAsync<string>("kmilaUi.theme.apply", Wire(choice)) ?? Resolved;
        Changed?.Invoke();
    }

    /// <summary>Puts Monaco on the Kmila theme; call once an editor finished loading.</summary>
    public Task SyncMonacoAsync() => js.TryInvokeVoidAsync("kmilaUi.theme.syncMonaco");

    /// <summary>The system switched between light and dark while in <see cref="ThemeChoice.Auto"/>.</summary>
    [JSInvokable]
    public void OnSystemThemeChanged(string resolved)
    {
        if (Choice != ThemeChoice.Auto) return;
        Resolved = resolved;
        Changed?.Invoke();
    }

    /// <summary>The three themes in the order every picker shows them (Settings, account menu).</summary>
    public static IReadOnlyList<ThemeOption> Options { get; } =
    [
        new(ThemeChoice.Light, "THEME_LIGHT", BlazorBootstrap.IconName.SunFill),
        new(ThemeChoice.Dark, "THEME_DARK", BlazorBootstrap.IconName.MoonStarsFill),
        new(ThemeChoice.Auto, "THEME_AUTO", BlazorBootstrap.IconName.CircleHalf),
    ];

    /// <summary>The label key of a choice.</summary>
    public static string LabelKeyOf(ThemeChoice c) => Options.First(o => o.Choice == c).LabelKey;

    /// <summary>The stored text of a choice.</summary>
    public static string Wire(ThemeChoice c) => c switch
    {
        ThemeChoice.Light => "light",
        ThemeChoice.Auto => "auto",
        _ => "dark",
    };

    /// <summary>A stored text as a choice; anything unknown or missing is <see cref="ThemeChoice.Dark"/>.</summary>
    public static ThemeChoice Parse(string? stored) => stored switch
    {
        "light" => ThemeChoice.Light,
        "auto" => ThemeChoice.Auto,
        _ => ThemeChoice.Dark,
    };

    public void Dispose() => _self?.Dispose();
}
