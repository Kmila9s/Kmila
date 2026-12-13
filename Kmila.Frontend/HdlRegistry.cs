namespace Kmila.Frontend;

/// <summary>
/// The HDL languages Kmila supports and the <see cref="IHdlFrontend"/> of each one: immutable, so loads in
/// several threads read it without a lock (v3.2.7 C7a). <see cref="Default"/> is the product's;
/// <see cref="HdlLanguages"/> and <see cref="Frontends"/> answer from it. A test that needs another
/// language builds its own registry with <see cref="With"/> and passes it, instead of changing the shared one.
/// </summary>
public sealed class HdlRegistry
{
    private readonly IReadOnlyList<HdlLanguage> _languages;
    private readonly IReadOnlyDictionary<string, IHdlFrontend> _frontends;

    private HdlRegistry(IReadOnlyList<HdlLanguage> languages, IReadOnlyDictionary<string, IHdlFrontend> frontends)
    {
        _languages = languages;
        _frontends = frontends;
    }

    /// <summary>The languages and front-ends Kmila ships: VHDL.</summary>
    public static HdlRegistry Default { get; } = new(
        [HdlLanguages.Vhdl],
        new Dictionary<string, IHdlFrontend>(StringComparer.OrdinalIgnoreCase) { [HdlLanguages.Vhdl.Id] = new VhdlFrontend() });

    /// <summary>
    /// This registry plus <paramref name="language"/>, with <paramref name="frontend"/> when it has one (a language
    /// without a front-end is listed but not loadable). Used by tests to prove a new language is required everywhere.
    /// </summary>
    internal HdlRegistry With(HdlLanguage language, IHdlFrontend? frontend = null)
    {
        var frontends = new Dictionary<string, IHdlFrontend>(_frontends.ToDictionary(), StringComparer.OrdinalIgnoreCase);
        if (frontend is not null) frontends[language.Id] = frontend;
        return new([.. _languages, language], frontends);
    }

    /// <summary>Languages that are fully supported (front-end + reference simulator), in preference order.</summary>
    public IReadOnlyList<HdlLanguage> Languages => _languages;

    /// <summary>Finds a supported language by id (case-insensitive), or null.</summary>
    public HdlLanguage? FromId(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null
        : _languages.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The language that owns <paramref name="path"/>'s extension, or null.</summary>
    public HdlLanguage? FromPath(string? path) =>
        string.IsNullOrEmpty(path) ? null : _languages.FirstOrDefault(l => l.Owns(path));

    /// <summary>The front-end for <paramref name="language"/>.</summary>
    /// <exception cref="NotSupportedException">No front-end is registered for the language.</exception>
    public IHdlFrontend For(HdlLanguage language) =>
        _frontends.TryGetValue(language.Id, out var fe) ? fe
        : throw new NotSupportedException($"No front-end registered for {language.DisplayName}.");

    /// <summary>The front-end of the language <paramref name="design"/> is written in (<see cref="Interpreter.Ir.IrDesign.Language"/>).</summary>
    /// <exception cref="NotSupportedException">No front-end is registered for that language.</exception>
    public IHdlFrontend For(Interpreter.Ir.IrDesign design) =>
        For(FromId(design.Language)
            ?? throw new NotSupportedException($"design \"{design.Name}\" is written in \"{design.Language}\", a language Kmila has no front-end for"));

    /// <summary>The front-end for the language that owns <paramref name="path"/>.</summary>
    /// <exception cref="NotSupportedException">The file is not a supported HDL source.</exception>
    public IHdlFrontend ForPath(string path) =>
        For(FromPath(path) ?? throw new NotSupportedException($"'{Path.GetFileName(path)}' is not a supported HDL source."));

    /// <summary>
    /// The front-end for a set of sources: their language's, or — when they are in more than one
    /// language (C25) — a <see cref="MixedFrontend"/> over each language's front-end.
    /// </summary>
    /// <exception cref="NotSupportedException">No HDL source, or a language without a front-end.</exception>
    public IHdlFrontend ForSources(IEnumerable<string> paths)
    {
        var languages = paths.Select(FromPath).OfType<HdlLanguage>().Distinct().ToList();
        return languages.Count switch
        {
            0 => throw new NotSupportedException("No supported HDL source found."),
            1 => For(languages[0]),
            _ => new MixedFrontend(this, languages.Select(For).ToList()),
        };
    }
}
