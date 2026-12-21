namespace Kmila.Frontend;

/// <summary>
/// The libraries of one language (v3.3.1 A3): compiles what a design's sources import, for the load to seed
/// (<see cref="DesignRequest.Libraries"/>). A language without libraries has no service.
/// </summary>
public interface IHdlLibraryService
{
    /// <summary>The language whose sources this service reads.</summary>
    HdlLanguage Language { get; }

    /// <summary>
    /// Compiles the libraries <paramref name="sources"/> import (only this language's files); null when nothing needed compiling.
    /// </summary>
    /// <exception cref="Parser.Models.ParserException">A referenced library is unknown: the error is at the clause that names it.</exception>
    Task<PreparedLibraries?> PrepareAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken = default);
}

/// <summary>
/// The library services of a host, one per language that has libraries (v3.3.1 A3): a design in several languages
/// gets each language's libraries from its own files.
/// </summary>
public sealed class HdlLibraries
{
    private readonly IReadOnlyList<IHdlLibraryService> _services;

    /// <param name="services">At most one service per language.</param>
    public HdlLibraries(params IHdlLibraryService[] services)
    {
        var twice = services.GroupBy(s => s.Language.Id).FirstOrDefault(g => g.Count() > 1);
        if (twice is not null)
            throw new ArgumentException($"two library services for the language \"{twice.Key}\": a host registers one per language", nameof(services));
        _services = services;
    }

    /// <summary>
    /// The libraries <paramref name="sources"/> import, each language's compiled from its own files; null when nothing
    /// needed compiling (or the host has no library service).
    /// </summary>
    public async Task<PreparedLibraries?> PrepareAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken = default)
    {
        PreparedLibraries? all = null;
        foreach (var service in _services)
        {
            var own = sources.Where(service.Language.Owns).ToList();
            if (own.Count == 0) continue;
            if (await service.PrepareAsync(own, cancellationToken).ConfigureAwait(false) is { } prepared)
                all = all is null ? prepared : all.With(prepared);
        }
        return all;
    }
}

/// <summary>One symbol a compiled library publishes, as the UI lists it (v3.3.1 A3).</summary>
/// <param name="Kind">What it is (<c>Function</c>, <c>Procedure</c>, <c>Type</c>, <c>Constant</c>…).</param>
/// <param name="Name">Its name as declared.</param>
public sealed record HdlLibrarySymbol(string Kind, string Name);

/// <summary>A compiled library as the UI lists it (v3.3.1 A3): its name and what it publishes.</summary>
public sealed record HdlLibraryView(string Name, IReadOnlyList<HdlLibrarySymbol> Symbols);
