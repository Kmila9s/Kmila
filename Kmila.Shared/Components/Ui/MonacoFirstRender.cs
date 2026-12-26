namespace Kmila.Shared.Components.Ui;

using Microsoft.Extensions.Logging;

/// <summary>
/// The one guard for a race in the first render of BlazorMonaco's editors (<see cref="KCodeEditor"/> and
/// <see cref="KDiffEditor"/>). Their first after-render awaits a round trip to the browser
/// (<c>blazorMonaco.editor.setWasm</c>) and only then creates the browser editor with its .NET reference. When the page
/// changes in that gap (a quick navigation away, a drawer closed at once), the component is disposed, the reference with
/// it, and the library's <see cref="ObjectDisposedException"/> ends the whole circuit: the page the user went to stops
/// answering. A disposed editor has nothing to create, so that one exception, and only after the editor was disposed, is
/// logged and dropped; anything else still reaches the renderer.
/// </summary>
internal static class MonacoFirstRender
{
    /// <summary>
    /// Runs the editor's own after-render (<paramref name="render"/>) unless it was already disposed; true when it ran to
    /// the end (on the first render, the browser editor then exists).
    /// </summary>
    public static async Task<bool> RunAsync(Func<Task> render, Func<bool> disposed, ILogger log, string id)
    {
        if (disposed()) return false;
        try
        {
            await render();
            return true;
        }
        catch (ObjectDisposedException e) when (disposed())
        {
            // Best effort by design (regla 25): the editor left the page before Monaco was created, so there is no
            // browser editor to make and nothing the user lost. Logged so the case stays visible in the server log.
            log.LogDebug("Monaco editor {Id} was disposed before the browser created it ({Object}); nothing to create.", id, e.ObjectName);
            return false;
        }
    }
}
