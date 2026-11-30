using Kmila.Shared.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;

namespace Kmila;

/// <summary>
/// MAUI implementation of <see cref="IExternalLinkOpener"/>. Opens external
/// URLs in the user's system browser via the platform <see cref="Launcher"/>,
/// because <c>window.open(url, "_blank")</c> is a no-op inside the
/// BlazorWebView (WKWebView / WebView2) — see the interface docs and issue #8.
/// </summary>
public class KmilaMauiExternalLinkOpener(ILogger<KmilaMauiExternalLinkOpener> logger) : IExternalLinkOpener
{
    /// <inheritdoc />
    public async Task OpenAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            logger.LogWarning("[Links] {Url} is not an absolute URL; it was not opened", url);
            return;
        }
        try { await Launcher.Default.OpenAsync(uri); }
        catch (Exception ex)
        {
            // No launcher on this platform (or it refused the URL): the link is not opened.
            logger.LogWarning(ex, "[Links] {Url} could not be opened in the system browser: {Reason}", url, ex.Message);
        }
    }
}
