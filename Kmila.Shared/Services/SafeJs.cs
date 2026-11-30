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
    public async Task<bool> TryInvokeVoidAsync(string identifier, params object?[]? args)
    {
        try
        {
            await js.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            // Prerender or teardown: the call is retried by the next render or user action.
            return false;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[JS] the call to {Function} failed: {Reason}", identifier, ex.Message);
            return false;
        }
    }

    /// <summary>Calls <paramref name="identifier"/> for a result; default when it did not complete (a real failure is logged).</summary>
    public async Task<T?> TryInvokeAsync<T>(string identifier, params object?[]? args)
    {
        try
        {
            return await js.InvokeAsync<T>(identifier, args);
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            // Prerender or teardown: the call is retried by the next render or user action.
            return default;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[JS] the call to {Function} failed: {Reason}", identifier, ex.Message);
            return default;
        }
    }
}
