using Kmila.Shared.Services.VisualRun;
using Microsoft.AspNetCore.Components;

namespace Kmila.Shared.Components.VisualRun;

/// <summary>
/// A side panel of the Visual (UI2-A3): it draws from the session's host and draws again when
/// the session says the host changed.
/// </summary>
public abstract class VisualSessionPane : ComponentBase, IDisposable
{
    /// <summary>The link to the Visual panel.</summary>
    [Parameter, EditorRequired] public VisualSession Session { get; set; } = default!;

    private VisualSession? _subscribed;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_subscribed, Session)) return;
        if (_subscribed is not null) _subscribed.Changed -= OnChanged;
        _subscribed = Session;
        Session.Changed += OnChanged;
    }

    private void OnChanged() => InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        if (_subscribed is not null) _subscribed.Changed -= OnChanged;
        GC.SuppressFinalize(this);
    }
}
