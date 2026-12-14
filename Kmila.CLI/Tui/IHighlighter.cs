using Kmila.Frontend;

namespace Kmila.CLI.Tui;

/// <summary>
/// Colors one editor line of the TUI for one HDL language. A new language adds its own
/// implementation to <see cref="Highlighters"/>, the way <see cref="Frontends"/> registers front-ends.
/// </summary>
public interface IHighlighter
{
    /// <summary>Language this highlighter colors.</summary>
    HdlLanguage Language { get; }

    /// <summary>Per-character attributes for <paramref name="line"/>: index i is the color of character i.</summary>
    Attr[] Colorize(string line);
}

/// <summary>The TUI highlighter of each HDL language.</summary>
public static class Highlighters
{
    private static readonly IReadOnlyList<IHighlighter> All = [new VhdlHighlighter()];

    /// <summary>
    /// The attributes of <paramref name="line"/> with the highlighter of <paramref name="path"/>'s language; plain text
    /// (<see cref="Attr.Default"/>) when the file is not a source of a language with a highlighter.
    /// </summary>
    public static Attr[] Colorize(string? path, string line)
    {
        var language = HdlLanguages.FromPath(path);
        if (language is not null && All.FirstOrDefault(h => h.Language == language) is { } highlighter)
            return highlighter.Colorize(line);
        var plain = new Attr[line.Length];
        Array.Fill(plain, Attr.Default);
        return plain;
    }
}
