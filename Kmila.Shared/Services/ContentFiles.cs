using System.Net;

namespace Kmila.Shared.Services;

/// <summary>
/// How the content readers (lessons, concepts, practices, templates) tell an absent file — expected:
/// a translation that does not exist falls back to English — from a file that exists and cannot be
/// read (corrupt JSON, an I/O error), which they log with the path and the reason (v3.2.5 H).
/// </summary>
public static class ContentFiles
{
    /// <summary>
    /// True when <paramref name="ex"/> says the file is not there: not found on disk (Web, MAUI)
    /// or by HTTP (Wasm).
    /// </summary>
    public static bool IsMissing(Exception ex) =>
        ex is FileNotFoundException or DirectoryNotFoundException
        || ex is HttpRequestException { StatusCode: HttpStatusCode.NotFound };
}
