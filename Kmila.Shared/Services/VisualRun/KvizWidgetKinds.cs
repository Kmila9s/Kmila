using System.Globalization;
using System.Text.Json;
using BlazorBootstrap;

namespace Kmila.Shared.Services.VisualRun;

/// <summary>The four families of the Visual editor's palette.</summary>
public enum WidgetGroup
{
    Inputs,
    Leds,
    Displays,
    Actuators,
}

/// <summary>
/// One kind of widget: how the palette, the inspector and the widget list name it, and what a
/// new one starts as. The pins and modes of a kind live in <see cref="KvizWidgetCatalog"/>.
/// </summary>
/// <param name="Type">The type stored in the .kviz (<see cref="KvizComponent.Type"/>).</param>
/// <param name="LabelKey">The dictionary key of its name.</param>
/// <param name="Icon">Its glyph, the same in the palette, the inspector and the list.</param>
/// <param name="Group">Its palette family.</param>
/// <param name="IdPrefix">The start of a new widget's id.</param>
/// <param name="X">Where a widget added by a tap lands (a drop puts it where it was dropped).</param>
/// <param name="Y">See <paramref name="X"/>; the defaults stay inside a phone-wide viewport.</param>
/// <param name="Defaults">The configuration a new widget starts with: strings, ints or bools.</param>
public sealed record WidgetKind(
    string Type, string LabelKey, IconName Icon, WidgetGroup Group,
    string IdPrefix, double X, double Y, IReadOnlyDictionary<string, object> Defaults)
{
    /// <summary>A new widget of this kind, unwired, at its default place.</summary>
    public KvizComponent Spawn() => new()
    {
        Id = $"{IdPrefix}-{Guid.NewGuid().ToString("N")[..6]}",
        Type = Type,
        Position = new KvizPosition { X = X, Y = Y },
        Config = Defaults.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value, kv.Value.GetType())),
        Bindings = new(),
    };
}

/// <summary>
/// The kinds of widget the Visual editor offers (UI1-E), in palette order: the single place that
/// names them, gives their glyph and family, and says what a new one starts as. Beginners get
/// the raw, pin-level mode of every widget; the assisted «Expert» modes are opt-in in Advanced.
/// </summary>
public static class KvizWidgetKinds
{
    public static IReadOnlyList<WidgetKind> All { get; } =
    [
        // Inputs
        new("button", "VISUAL_PALETTE_BUTTON", IconName.CircleFill, WidgetGroup.Inputs, "btn", 120, 220,
            new Dictionary<string, object> { ["label"] = "BTN" }),
        new("switch", "VISUAL_PALETTE_SWITCH", IconName.ToggleOn, WidgetGroup.Inputs, "sw", 220, 220,
            new Dictionary<string, object> { ["label"] = "SW", ["defaultState"] = "0" }),
        new("multi-switch", "VISUAL_PALETTE_MULTI_SWITCH", IconName.Sliders, WidgetGroup.Inputs, "mswitch", 60, 460,
            new Dictionary<string, object> { ["mode"] = "per-bit", ["count"] = 4, ["bounce"] = false }),
        new("keypad-matrix", "VISUAL_PALETTE_KEYPAD", IconName.Grid, WidgetGroup.Inputs, "kpd", 60, 340,
            new Dictionary<string, object> { ["mode"] = "raw-scan", ["rows"] = 4, ["cols"] = 4 }),
        // LEDs
        new("led", "VISUAL_PALETTE_LED", IconName.Lightbulb, WidgetGroup.Leds, "led", 320, 220,
            new Dictionary<string, object> { ["color"] = "red" }),
        new("led-array", "VISUAL_PALETTE_LED_ARRAY", IconName.Grid, WidgetGroup.Leds, "ledarr", 60, 460,
            new Dictionary<string, object> { ["length"] = 4, ["color"] = "red", ["orientation"] = "h" }),
        new("matrix-3x3", "VISUAL_PALETTE_LED_MATRIX", IconName.Grid3X3Gap, WidgetGroup.Leds, "mtx", 60, 340,
            new Dictionary<string, object> { ["mode"] = "raw", ["color"] = "red", ["brightness"] = 100 }),
        new("matrix-3x3-rgb", "VISUAL_PALETTE_RGB_MATRIX", IconName.Grid3X3GapFill, WidgetGroup.Leds, "rgb", 60, 460,
            new Dictionary<string, object> { ["mode"] = "raw", ["brightness"] = 100 }),
        // Displays
        new("seven-seg", "VISUAL_PALETTE_SEVEN_SEG", IconName.Display, WidgetGroup.Displays, "7seg", 220, 340,
            new Dictionary<string, object> { ["mode"] = "raw", ["polarity"] = "cathode", ["color"] = "red" }),
        new("seven-seg-bank", "VISUAL_PALETTE_SEVEN_SEG_BANK", IconName.Display, WidgetGroup.Displays, "7segbank", 60, 340,
            new Dictionary<string, object> { ["digits"] = 4, ["color"] = "red" }),
        new("lcd-hd44780", "VISUAL_PALETTE_LCD", IconName.Display, WidgetGroup.Displays, "lcd", 60, 340,
            new Dictionary<string, object> { ["mode"] = "raw-4bit", ["rows"] = 2, ["cols"] = 16 }),
        new("dot-matrix", "VISUAL_PALETTE_DOT_MATRIX", IconName.Grid3X3Gap, WidgetGroup.Displays, "dmx", 60, 340,
            new Dictionary<string, object> { ["rows"] = 8, ["cols"] = 8, ["color"] = "red", ["brightness"] = 100 }),
        // Actuators
        new("buzzer-piezo", "VISUAL_PALETTE_BUZZER", IconName.VolumeUpFill, WidgetGroup.Actuators, "buz", 60, 580,
            new Dictionary<string, object> { ["mode"] = "signal" }),
        new("stepper", "VISUAL_PALETTE_STEPPER", IconName.ArrowRepeat, WidgetGroup.Actuators, "step", 60, 340,
            new Dictionary<string, object> { ["stepsPerRev"] = 200, ["direction"] = "auto" }),
    ];

    /// <summary>The palette's families, in order.</summary>
    public static IReadOnlyList<WidgetGroup> Groups { get; } = [WidgetGroup.Inputs, WidgetGroup.Leds, WidgetGroup.Displays, WidgetGroup.Actuators];

    private static readonly Dictionary<string, WidgetKind> ByType = All.ToDictionary(k => k.Type, StringComparer.Ordinal);

    /// <summary>The kind of <paramref name="type"/>, or null for a type this version does not know.</summary>
    public static WidgetKind? Of(string type) => ByType.GetValueOrDefault(type);

    /// <summary>The glyph of <paramref name="type"/>; a gear for an unknown type.</summary>
    public static IconName IconOf(string type) => Of(type)?.Icon ?? IconName.Gear;

    /// <summary>
    /// A widget's name with what tells it apart (a button's label, a LED's colour, a display's
    /// size or mode), as the inspector, the widget list and the selection bar show it.
    /// </summary>
    /// <param name="c">The widget.</param>
    /// <param name="advanced">Advanced mode: a display shows its stored mode rather than the raw one.</param>
    /// <param name="t">The dictionary lookup (Traductor.T).</param>
    public static string DisplayName(KvizComponent c, bool advanced, Func<string, string> t) => c.Type switch
    {
        "led" => string.Format(CultureInfo.CurrentCulture, t("VISUAL_WIRING_ROW_LED"), ColorName(c.Config.GetString("color", "red"), t)),
        "button" => string.Format(CultureInfo.CurrentCulture, t("VISUAL_WIRING_ROW_BUTTON"), c.Config.GetString("label", "BTN")),
        "switch" => string.Format(CultureInfo.CurrentCulture, t("VISUAL_WIRING_ROW_SWITCH"), c.Config.GetString("label", "SW")),
        "led-array" => string.Format(CultureInfo.CurrentCulture, t("VISUAL_WIRING_ROW_LED_ARRAY"), c.Config.GetInt("length", 4)),
        "stepper" => string.Format(CultureInfo.CurrentCulture, t("VISUAL_WIRING_ROW_STEPPER"), c.Config.GetInt("stepsPerRev", 200)),
        "seven-seg" => string.Format(CultureInfo.CurrentCulture, t("VISUAL_WIRING_ROW_SEVEN_SEG"), KvizWidgetCatalog.EffectiveMode(c, advanced)),
        "seven-seg-bank" => $"{t("VISUAL_PALETTE_SEVEN_SEG_BANK")} ({Math.Clamp(c.Config.GetInt("digits", 4), 2, 8)} × {KvizWidgetCatalog.EffectiveMode(c, advanced)})",
        _ => Of(c.Type) is { } k ? t(k.LabelKey) : c.Type,
    };

    private static string ColorName(string color, Func<string, string> t) => color switch
    {
        "red" => t("VISUAL_MATRIX_COLOR_RED"),
        "green" => t("VISUAL_MATRIX_COLOR_GREEN"),
        "blue" => t("VISUAL_MATRIX_COLOR_BLUE"),
        "yellow" => t("VISUAL_MATRIX_COLOR_YELLOW"),
        "white" => t("VISUAL_MATRIX_COLOR_WHITE"),
        _ => color,
    };

    public static string GroupLabelKey(WidgetGroup g) => g switch
    {
        WidgetGroup.Inputs => "VISUAL_PALETTE_GROUP_INPUTS",
        WidgetGroup.Leds => "VISUAL_PALETTE_GROUP_LEDS",
        WidgetGroup.Displays => "VISUAL_PALETTE_GROUP_DISPLAYS",
        _ => "VISUAL_PALETTE_GROUP_ACTUATORS",
    };

    public static IconName GroupIcon(WidgetGroup g) => g switch
    {
        WidgetGroup.Inputs => IconName.ToggleOn,
        WidgetGroup.Leds => IconName.Lightbulb,
        WidgetGroup.Displays => IconName.Display,
        _ => IconName.VolumeUpFill,
    };
}
