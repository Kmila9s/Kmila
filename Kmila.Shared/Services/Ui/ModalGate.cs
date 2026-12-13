using BlazorBootstrap;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// A BlazorBootstrap <see cref="BlazorBootstrap.Modal"/> that closes even when asked during its fade-in. Bootstrap
/// ignores <c>hide()</c> while a modal is still opening, so a dialog closed right after it opened (a quick submit,
/// a test) stayed on screen over the page. Every programmatic open and close of such a dialog goes through here:
/// the close waits until the dialog reports being shown (a fraction of a second, bounded).
/// </summary>
/// <remarks>
/// Markup: <c>&lt;Modal @ref="_gate.Modal" OnShown="_gate.Shown" … /&gt;</c>; code: <see cref="ShowAsync{T}"/> and
/// <see cref="HideAsync"/>.
/// </remarks>
public sealed class ModalGate(string what)
{
    /// <summary>How long a close waits for the dialog to finish opening before closing it anyway.</summary>
    public static readonly TimeSpan ShownWait = TimeSpan.FromSeconds(2);

    private TaskCompletionSource _shown = NewShown(done: true);

    /// <summary>The dialog (set by <c>@ref</c>).</summary>
    public Modal Modal { get; set; } = default!;

    /// <summary>The dialog's <c>OnShown</c>: it finished opening.</summary>
    public void Shown() => _shown.TrySetResult();

    /// <summary>Opens the dialog with component <typeparamref name="T"/> and its parameters.</summary>
    public Task ShowAsync<T>(string title, Dictionary<string, object>? parameters = null) where T : IComponent
    {
        _shown = NewShown(done: false);
        return Modal.ShowAsync<T>(title, null, parameters);
    }

    /// <summary>Closes the dialog once it has finished opening; after <see cref="ShownWait"/> it closes it anyway and says so.</summary>
    public async Task HideAsync(ILogger logger)
    {
        var shown = _shown.Task;
        if (await Task.WhenAny(shown, Task.Delay(ShownWait)) != shown)
            logger.LogWarning("[ModalGate] The {What} dialog did not report being shown within {Seconds} s; closing it anyway.",
                what, ShownWait.TotalSeconds);
        await Modal.HideAsync();
    }

    private static TaskCompletionSource NewShown(bool done)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (done) tcs.SetResult();
        return tcs;
    }
}
