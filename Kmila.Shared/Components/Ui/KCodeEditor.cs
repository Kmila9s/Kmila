namespace Kmila.Shared.Components.Ui;

using BlazorMonaco.Editor;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

/// <summary>
/// BlazorMonaco's <see cref="StandaloneCodeEditor"/>, minus the race of its first render that ends the circuit when the
/// editor leaves the page before Monaco creates it (<see cref="MonacoFirstRender"/>).
/// Every Monaco code editor of the App is this one.
/// </summary>
public sealed class KCodeEditor : StandaloneCodeEditor
{
    private bool _disposed;

    [Inject] private ILogger<KCodeEditor> Log { get; set; } = default!;

    protected override Task OnAfterRenderAsync(bool firstRender) =>
        MonacoFirstRender.RunAsync(() => base.OnAfterRenderAsync(firstRender), () => _disposed, Log, Id);

    public override void Dispose()
    {
        _disposed = true;
        base.Dispose();
    }
}
