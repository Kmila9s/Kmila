using Microsoft.AspNetCore.Components.WebView.Maui;

namespace Kmila.WinUI;

/// <summary>
/// Serves the app's <c>.mjs</c> files as JavaScript. On Windows, MAUI's BlazorWebView has its own list of content types and
/// <c>.mjs</c> is not in it (10.0.110; the other platforms use ASP.NET Core's list, which has it): it answers
/// <c>application/octet-stream</c> and WebView2 refuses to run a module script of that type, so Mermaid drew no diagram.
/// </summary>
internal static class ModuleScripts
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "wwwroot");
    private static readonly Dictionary<string, string> Headers = new() { ["Content-Type"] = "text/javascript", ["Cache-Control"] = "no-cache" };

    /// <summary>Answers the requests of <paramref name="webView"/> for module scripts of the app; every other one is left to MAUI.</summary>
    public static void ServeAsJavaScript(BlazorWebView webView) => webView.WebResourceRequested += static (_, e) =>
    {
        var path = Uri.UnescapeDataString(e.Uri.AbsolutePath);
        if (!path.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase)) return;
        var file = Path.GetFullPath(Path.Combine(Root, path.TrimStart('/')));
        // Not a file of the app: MAUI answers it, with its own 404.
        if (!file.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) return;
        e.Handled = true;
        e.SetResponse(200, "OK", Headers, File.OpenRead(file));
    };
}
