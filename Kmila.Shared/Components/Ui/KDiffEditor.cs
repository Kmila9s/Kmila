namespace Kmila.Shared.Components.Ui;

using BlazorMonaco.Editor;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

/// <summary>
/// BlazorMonaco's <see cref="StandaloneDiffEditor"/>, minus the race of its first render that ends the circuit when the
/// editor leaves the page before Monaco creates it (<see cref="MonacoFirstRender"/>), as <see cref="KCodeEditor"/> does
/// for the code editors. The App's one diff editor (the drawer of changes made outside Kmila) is this one.
/// </summary>
public sealed class KDiffEditor : StandaloneDiffEditor
{
    private bool _disposed;

    [Inject] private ILogger<KDiffEditor> Log { get; set; } = default!;

    /// <summary>
    /// Whether the browser created this editor: until then there is nothing to dispose there (Monaco answers «couldn't find
    /// the editor»), as when the drawer moves to another change before Monaco created this one.
    /// </summary>
    public bool Created { get; private set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (await MonacoFirstRender.RunAsync(() => base.OnAfterRenderAsync(firstRender), () => _disposed, Log, Id) && firstRender)
            Created = true;
    }

    public override void Dispose()
    {
        _disposed = true;
        base.Dispose();
    }
}
