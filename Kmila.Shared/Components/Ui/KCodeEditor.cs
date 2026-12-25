namespace Kmila.Shared.Components.Ui;

using BlazorMonaco.Editor;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

/// <summary>
/// BlazorMonaco's <see cref="StandaloneCodeEditor"/>, minus a race of its first render. Its first after-render awaits a
/// round trip to the browser (<c>blazorMonaco.editor.setWasm</c>) and only then creates the browser editor with its .NET
/// reference. When the page changes in that gap (a quick navigation away from the editor), the component is disposed,
/// the reference with it, and the library's <see cref="ObjectDisposedException"/> ends the whole circuit: the page the
/// user went to stops answering. A disposed editor has nothing to create, so that one exception, and only after this
/// editor was disposed, is logged and dropped; anything else still reaches the renderer.
/// Every Monaco code editor of the App is this one.
/// </summary>
public sealed class KCodeEditor : StandaloneCodeEditor
{
    private bool _disposed;

    [Inject] private ILogger<KCodeEditor> Log { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed) return;
        try
        {
            await base.OnAfterRenderAsync(firstRender);
        }
        catch (ObjectDisposedException e) when (_disposed)
        {
            // Best effort by design (regla 25): the editor left the page before Monaco was created, so there is no
            // browser editor to make and nothing the user lost. Logged so the case stays visible in the server log.
            Log.LogDebug("Monaco editor {Id} was disposed before the browser created it ({Object}); nothing to create.", Id, e.ObjectName);
        }
    }

    public override void Dispose()
    {
        _disposed = true;
        base.Dispose();
    }
}
