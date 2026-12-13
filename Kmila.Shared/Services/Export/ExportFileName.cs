namespace Kmila.Shared.Services.Export;

/// <summary>
/// The stem of an exported file's name (waveform image, schematic, VCD, project package): letters,
/// digits, «_», «-» and «.» stay; anything else, spaces included, becomes «_» (one «_» for a run of
/// them), so the name means the same on every file system and in a browser download.
/// </summary>
public static class ExportFileName
{
    /// <summary>Makes <paramref name="stem"/> safe; <paramref name="fallback"/> when nothing is left.</summary>
    public static string Safe(string? stem, string fallback)
    {
        var trimmed = (stem ?? string.Empty).Trim();
        if (trimmed.Length == 0) return fallback;
        var sb = new System.Text.StringBuilder(trimmed.Length);
        foreach (var c in trimmed)
        {
            var keep = char.IsLetterOrDigit(c) || c is '-' or '.';
            if (keep) sb.Append(c);
            else if (sb.Length == 0 || sb[^1] != '_') sb.Append('_');
        }
        return sb.ToString();
    }
}
