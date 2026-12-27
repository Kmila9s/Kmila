namespace Kmila.Shared.Services.Ui;

/// <summary>
/// The name of one user preference kept on this device (UI1). Every preference of the UI goes
/// through a typed key so a misspelt string never creates a second copy of the same setting.
/// </summary>
public sealed record PrefKey(string Name)
{
    /// <summary>Theme choice: <c>dark</c>, <c>light</c> or <c>auto</c> (read before first paint by kmila-shared-head.js).</summary>
    public static readonly PrefKey Theme = new("kmila-theme");

    /// <summary>Interface mode: <c>simple</c> or <c>advanced</c> (read before first paint by kmila-shared-head.js).</summary>
    public static readonly PrefKey Mode = new("kmila-ui-mode");

    /// <summary>How the waveforms are drawn: <c>kmila</c> or <c>classic</c> (<see cref="WaveStyleState"/>).</summary>
    public static readonly PrefKey WaveStyle = new("kmila-wave-style");

    /// <summary>The lessons' reading mode: <c>on</c> or <c>off</c> (read before first paint by kmila-shared-head.js; <see cref="ReadingModeState"/>).</summary>
    public static readonly PrefKey Reading = new("kmila-reading");

    /// <summary>The Visual palette's open families, comma-separated (<see cref="VisualRun.WidgetGroup"/> names).</summary>
    public static readonly PrefKey VisualPaletteGroups = new("kmila-visual-palette-groups");

    /// <summary>
    /// The code editors' font size in pixels, or absent to follow the text size (UI2-H2; read by
    /// <c>kmilaUi.editorFont</c> in kmila-ui.js, which applies it to every Monaco).
    /// </summary>
    public static readonly PrefKey EditorFontSize = new("kmila-editor-font-size");

    /// <summary>Whether the editor's timeline is folded.</summary>
    public static readonly PrefKey TimelineFolded = new("kmila-tl-folded");

    /// <summary>The editor workbench's saved arrangement for every project (UI2-A; JSON, <see cref="Workbench.WorkbenchLayoutJson"/>).</summary>
    public static readonly PrefKey Workbench = new("kmila-workbench");

    /// <summary>The arrangements the user saved under a name (UI2-A7; a JSON object, name to arrangement, <see cref="Workbench.WorkbenchNamedLayouts"/>).</summary>
    public static readonly PrefKey WorkbenchNamed = new("kmila-workbench-named");

    /// <summary>What every dismissed hint's key starts with.</summary>
    public const string HintPrefix = "kmila-hint.";

    /// <summary>A dismissed inline hint (<see cref="Components.Ui.KHint"/>) by its id.</summary>
    public static PrefKey Hint(string id) => new(HintPrefix + id);

    /// <summary>
    /// Keys of the interface that UI1 retired (the old advanced-mode switch, the bottom dock and the
    /// route tours' off switch). They are removed on each start so nothing reads a stale value.
    /// </summary>
    public static readonly IReadOnlyList<string> Retired =
    [
        "kmila-advanced-mode",
        "kmila-dock-snap", "kmila-dock-tab", "kmila-dock-height", "kmila-dock-collapsed",
        "kmila.tutorialsDisabled",
    ];

    /// <summary>Prefixes of retired keys that came one per item: the route tours' «seen» flags.</summary>
    public static readonly IReadOnlyList<string> RetiredPrefixes = ["kmila.tutorialSeen."];
}

/// <summary>
/// The only way the UI reads and writes its preferences on this device (localStorage). In
/// Kmila.Web the SQLite database is shared by every user of the server, so per-user interface
/// state never goes there. JS failures are logged by <see cref="SafeJs"/> (rule 25): a
/// preference that cannot be read falls back to its default, and one that cannot be written
/// lasts until the page is reloaded.
/// </summary>
public sealed class UserPreferences(SafeJs js)
{
    /// <summary>The stored value, or null when it was never set or storage is unavailable.</summary>
    public Task<string?> GetAsync(PrefKey key) => js.TryInvokeAsync<string?>("localStorage.getItem", key.Name);

    /// <summary>Stores <paramref name="value"/> under <paramref name="key"/>; false when storage could not be reached (SafeJs logged why).</summary>
    public Task<bool> SetAsync(PrefKey key, string value) => js.TryInvokeVoidAsync("localStorage.setItem", key.Name, value);

    /// <summary>Removes <paramref name="key"/>.</summary>
    public Task RemoveAsync(PrefKey key) => js.TryInvokeVoidAsync("localStorage.removeItem", key.Name);

    /// <summary>Removes the keys of retired interface (<see cref="PrefKey.Retired"/> and <see cref="PrefKey.RetiredPrefixes"/>).</summary>
    public Task RemoveRetiredAsync() =>
        js.TryInvokeVoidAsync("kmilaUi.prefs.removeRetired", PrefKey.Retired, PrefKey.RetiredPrefixes);

    /// <summary>
    /// Shows every dismissed hint again (Ajustes › Pistas): how many came back, or null when storage
    /// could not be reached (SafeJs logged why).
    /// </summary>
    public Task<int?> ResetHintsAsync() => js.TryInvokeAsync<int?>("kmilaUi.prefs.removePrefix", PrefKey.HintPrefix);
}
