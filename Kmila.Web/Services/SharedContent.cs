using System.Collections.Generic;
using System.IO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Kmila.Web.Services;

/// <summary>
/// Finds the Kmila.Shared content files (dictionaries, lessons, concepts, practices, templates,
/// sources) in a development checkout and in a published deployment: one probing rule for every
/// catalog. A file found but unreadable is not skipped: its error reaches the catalog, which
/// reports it with the path (v3.2.5 H, rule 25).
/// </summary>
internal static class SharedContent
{
    /// <summary>Where <paramref name="path"/> may live, in probing order (development first, then the published web root).</summary>
    public static IEnumerable<string> Candidates(IWebHostEnvironment env, string path)
    {
        yield return Path.Combine(env.ContentRootPath, "..", "Kmila.Shared", "wwwroot", path);
        yield return Path.Combine(Directory.GetCurrentDirectory(), "..", "Kmila.Shared", "wwwroot", path);
        if (!string.IsNullOrEmpty(env.WebRootPath) && Directory.Exists(env.WebRootPath))
        {
            yield return Path.Combine(env.WebRootPath, "_content", "Kmila.Shared", path);
            yield return Path.Combine(env.WebRootPath, path);
        }
    }

    /// <summary>Opens <paramref name="path"/> from the standard <see cref="Candidates"/>.</summary>
    public static Stream Open(IWebHostEnvironment env, string path, string what, ILogger logger) =>
        OpenFirst(Candidates(env, path), path, what, logger);

    /// <summary>
    /// Opens the first of <paramref name="candidates"/> that exists. When none does, the
    /// <see cref="FileNotFoundException"/> lists every location tried; a malformed candidate path
    /// is logged and skipped.
    /// </summary>
    public static Stream OpenFirst(IEnumerable<string> candidates, string path, string what, ILogger logger)
    {
        var tried = new List<string>();
        foreach (var candidate in candidates)
        {
            string full;
            try { full = Path.GetFullPath(candidate); }
            catch (System.Exception ex) when (ex is System.ArgumentException or System.NotSupportedException or PathTooLongException)
            {
                logger.LogWarning(ex, "[Content] {What} {Path}: the candidate location {Candidate} is not a valid path: {Reason}", what, path, candidate, ex.Message);
                tried.Add($"{candidate} (invalid path: {ex.Message})");
                continue;
            }
            tried.Add(full);
            if (File.Exists(full))
            {
                logger.LogDebug("[Content] {What} {Path} found at {Full}", what, path, full);
                return File.OpenRead(full);
            }
        }
        throw new FileNotFoundException($"{what} not found: {path}. Tried:\n  - {string.Join("\n  - ", tried)}", path);
    }
}
