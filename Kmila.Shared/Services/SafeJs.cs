using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Kmila.Shared.Services;

/// <summary>
/// The UI's calls into JavaScript that must not break the page when they fail (v3.2.5 H, rule
/// 25): a call during static prerender or after the circuit closed (the user left the page) is
/// expected and ignored; any other failure is logged with the JS function that failed, never
/// swallowed in silence. Components inject it as <c>SafeJs</c> (_Imports.razor).
/// </summary>
public sealed class SafeJs(IJSRuntime js, ILogger<SafeJs> logger)
{
    /// <summary>
    /// The two JS-interop failures that are not errors: static prerender (no JS yet) and a
    /// disconnected circuit (server-side Blazor lost its client, or the call was cancelled).
    /// </summary>
    public static bool IsTransient(Exception ex) =>
        ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException;

    /// <summary>Calls <paramref name="identifier"/>; false when it did not complete (a real failure is logged).</summary>
    public Task<bool> TryInvokeVoidAsync(string identifier, params object?[]? args) =>
        TryAsync(identifier, () => js.InvokeVoidAsync(identifier, args).AsTask());

    /// <summary>Calls <paramref name="identifier"/> for a result; default when it did not complete (a real failure is logged).</summary>
    public Task<T?> TryInvokeAsync<T>(string identifier, params object?[]? args) =>
        TryAsync<T>(identifier, () => js.InvokeAsync<T>(identifier, args).AsTask());

    /// <summary>
    /// Runs a JS-backed call that is not a plain function (a Monaco or Blockly component method,
    /// a JS module); false when it did not complete. <paramref name="what"/> names it in the log.
    /// </summary>
    public async Task<bool> TryAsync(string what, Func<Task> call)
    {
        try
        {
            await call();
            return true;
        }
        catch (Exception ex) when (Ignore(ex, what))
        {
            // Ignore logged it unless it was transient.
            return false;
        }
    }

    /// <summary>As <see cref="TryAsync(string, Func{Task})"/> for a call with a result; default when it did not complete.</summary>
    public async Task<T?> TryAsync<T>(string what, Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception ex) when (Ignore(ex, what))
        {
            // Ignore logged it unless it was transient.
            return default;
        }
    }

    /// <summary>
    /// Exception filter for a block of JS-backed calls whose failure the UI survives
    /// (<c>catch (Exception ex) when (SafeJs.Ignore(ex, "kmilaFoo"))</c>): a transient failure
    /// (prerender, teardown; retried by the next render or user action) is ignored, any other is
    /// logged with <paramref name="what"/> and the reason. Always true: the block's fallback runs.
    /// </summary>
    public bool Ignore(Exception ex, string what)
    {
        if (!IsTransient(ex))
            logger.LogWarning(ex, "[JS] the call to {Function} failed: {Reason}", what, ex.Message);
        return true;
    }
}
