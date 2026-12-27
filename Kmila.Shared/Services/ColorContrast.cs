using System.Globalization;

namespace Kmila.Shared.Services;

/// <summary>
/// WCAG 2 contrast for colours the app computes (diagram palettes, note skins): parses a CSS colour
/// (<c>#rgb</c>, <c>#rrggbb</c>, <c>rgb()</c>, <c>hsl()</c>), gives its relative luminance and the contrast
/// ratio of two colours, and picks the text colour that reads on a background. Theme tokens
/// (<c>var(--…)</c>) are not computed here: <c>Tests/ui/contrast.mjs</c> measures those in both themes.
/// </summary>
public static class ColorContrast
{
    /// <summary>The WCAG AA minimum for normal text.</summary>
    public const double MinimumText = 4.5;

    /// <summary>The app's soft text pair (slate 900 / slate 50), preferred when it reaches
    /// <see cref="MinimumText"/>.</summary>
    public const string DarkText = "#0f172a";
    /// <inheritdoc cref="DarkText"/>
    public const string LightText = "#f8fafc";

    /// <summary>
    /// The text colour for <paramref name="background"/>: the soft pair's better one if it reaches 4.5:1,
    /// else pure black or white (one of the two always reaches 4.58:1 on any opaque colour).
    /// </summary>
    /// <exception cref="ArgumentException">The colour is not one this class parses (a theme token, a
    /// name): the message says which and what is accepted.</exception>
    public static string TextOn(string background) => TextOn(Parse(background));

    /// <inheritdoc cref="TextOn(string)"/>
    public static string TextOn(int r, int g, int b) => TextOn((r / 255.0, g / 255.0, b / 255.0));

    private static string TextOn((double R, double G, double B) bg)
    {
        double l = Luminance(bg);
        double onDark = Ratio(l, Luminance(Parse(DarkText)));
        double onLight = Ratio(l, Luminance(Parse(LightText)));
        if (Math.Max(onDark, onLight) >= MinimumText) return onDark >= onLight ? DarkText : LightText;
        return Ratio(l, 0) >= Ratio(l, 1) ? "#000000" : "#ffffff";
    }

    /// <summary>The WCAG contrast ratio (1–21) of two colours.</summary>
    /// <exception cref="ArgumentException">Either colour is not one this class parses.</exception>
    public static double Ratio(string a, string b) => Ratio(Luminance(Parse(a)), Luminance(Parse(b)));

    private static double Ratio(double la, double lb) => (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);

    /// <summary>WCAG relative luminance (0–1) of an sRGB colour with channels in 0–1.</summary>
    private static double Luminance((double R, double G, double B) c)
    {
        static double Lin(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    /// <summary>Whether <paramref name="css"/> is a colour this class parses.</summary>
    public static bool CanParse(string? css) => TryParse(css, out _);

    private static (double R, double G, double B) Parse(string css)
        => TryParse(css, out var rgb)
            ? rgb
            : throw new ArgumentException(
                $"«{css}» is not a colour ColorContrast can measure: it takes #rgb, #rrggbb, rgb(r g b) or hsl(h s% l%). "
                + "Theme tokens (var(--…)) are checked by Tests/ui/contrast.mjs, not here.", nameof(css));

    private static bool TryParse(string? css, out (double R, double G, double B) rgb)
    {
        rgb = default;
        if (string.IsNullOrWhiteSpace(css)) return false;
        string s = css.Trim().ToLowerInvariant();
        if (s.StartsWith('#')) return TryParseHex(s[1..], out rgb);
        int open = s.IndexOf('('), close = s.LastIndexOf(')');
        if (open < 0 || close < open) return false;
        string fn = s[..open].Trim();
        var parts = s[(open + 1)..close].Split([' ', ',', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3) return false;
        if (fn is "rgb" or "rgba")
        {
            if (!TryChannel(parts[0], 255, out var r) || !TryChannel(parts[1], 255, out var g) || !TryChannel(parts[2], 255, out var b)) return false;
            rgb = (r, g, b);
            return true;
        }
        if (fn is "hsl" or "hsla")
        {
            if (!double.TryParse(parts[0].Replace("deg", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var h)
                || !TryChannel(parts[1], 1, out var sat) || !TryChannel(parts[2], 1, out var light)) return false;
            rgb = FromHsl(h, sat, light);
            return true;
        }
        return false;
    }

    /// <summary>A channel: a percentage, or a plain number out of <paramref name="scale"/>; to 0–1.</summary>
    private static bool TryChannel(string text, double scale, out double value)
    {
        bool pct = text.EndsWith('%');
        bool ok = double.TryParse(pct ? text[..^1] : text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v);
        value = Math.Clamp(pct ? v / 100 : v / scale, 0, 1);
        return ok;
    }

    private static bool TryParseHex(string hex, out (double R, double G, double B) rgb)
    {
        rgb = default;
        if (hex.Length is 3 or 4) hex = string.Concat(hex[0], hex[0], hex[1], hex[1], hex[2], hex[2]);
        if (hex.Length is not (6 or 8)) return false;
        if (!int.TryParse(hex.AsSpan(0, 6), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v)) return false;
        rgb = (((v >> 16) & 0xff) / 255.0, ((v >> 8) & 0xff) / 255.0, (v & 0xff) / 255.0);
        return true;
    }

    private static (double R, double G, double B) FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360 / 360;
        if (s == 0) return (l, l, l);
        double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
        return (Hue(p, q, h + 1.0 / 3), Hue(p, q, h), Hue(p, q, h - 1.0 / 3));
    }
}
