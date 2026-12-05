namespace Kmila.Frontend;

/// <summary>Resolves the <see cref="IHdlFrontend"/> for a language or a set of files.</summary>
public static class Frontends
{
    private static readonly Dictionary<string, IHdlFrontend> _byId = new(StringComparer.OrdinalIgnoreCase)
    {
        [HdlLanguages.Vhdl.Id] = new VhdlFrontend(),
    };

    /// <summary>The front-end for <paramref name="language"/>.</summary>
    /// <exception cref="NotSupportedException">No front-end is registered for the language.</exception>
    public static IHdlFrontend For(HdlLanguage language) =>
        _byId.TryGetValue(language.Id, out var fe) ? fe
        : throw new NotSupportedException($"No front-end registered for {language.DisplayName}.");

    /// <summary>The front-end of the language <paramref name="design"/> is written in (<see cref="Interpreter.Ir.IrDesign.Language"/>).</summary>
    /// <exception cref="NotSupportedException">No front-end is registered for that language.</exception>
    public static IHdlFrontend For(Interpreter.Ir.IrDesign design) =>
        For(HdlLanguages.FromId(design.Language)
            ?? throw new NotSupportedException($"design \"{design.Name}\" is written in \"{design.Language}\", a language Kmila has no front-end for"));

    /// <summary>The front-end for the language that owns <paramref name="path"/>.</summary>
    /// <exception cref="NotSupportedException">The file is not a supported HDL source.</exception>
    public static IHdlFrontend ForPath(string path) =>
        For(HdlLanguages.FromPath(path) ?? throw new NotSupportedException($"'{Path.GetFileName(path)}' is not a supported HDL source."));

    /// <summary>
    /// The front-end for a set of sources: their language's, or — when they are in more than one
    /// language (C25) — a <see cref="MixedFrontend"/> over each language's front-end.
    /// </summary>
    /// <exception cref="NotSupportedException">No HDL source, or a language without a front-end.</exception>
    public static IHdlFrontend ForSources(IEnumerable<string> paths)
    {
        var languages = paths.Select(HdlLanguages.FromPath).OfType<HdlLanguage>().Distinct().ToList();
        return languages.Count switch
        {
            0 => throw new NotSupportedException("No supported HDL source found."),
            1 => For(languages[0]),
            _ => new MixedFrontend(languages.Select(For).ToList()),
        };
    }

    /// <summary>Registers <paramref name="frontend"/> for <paramref name="language"/> (test-only hook, like <see cref="HdlLanguages.RegisterForTesting"/>).</summary>
    internal static IDisposable RegisterForTesting(HdlLanguage language, IHdlFrontend frontend)
    {
        var languageRegistration = HdlLanguages.RegisterForTesting(language);
        _byId[language.Id] = frontend;
        return new Unregister(language, languageRegistration);
    }

    private sealed class Unregister(HdlLanguage language, IDisposable languageRegistration) : IDisposable
    {
        public void Dispose()
        {
            _byId.Remove(language.Id);
            languageRegistration.Dispose();
        }
    }
}
