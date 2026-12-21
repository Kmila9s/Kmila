using System.Reflection;

namespace Kmila.Mcp;

/// <summary>
/// Runs one tool at a time. The engine reports through the process-wide <see cref="Console.Out"/> (the CLI services
/// swap it while they run), so two tools at once would mix their output: a client that calls in parallel waits
/// its turn instead. A tool's failure leaves here as a clear error (<see cref="ToolErrors.From"/>, rule 25).
/// </summary>
internal static class ToolGate
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>The server's version, as the assembly says.</summary>
    public static string Version { get; } =
        typeof(ToolGate).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>Runs <paramref name="work"/> once the tool before it is done; a failure becomes a clear tool error.</summary>
    public static async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return await work().ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException) { throw ToolErrors.From(ex); }
        finally { Gate.Release(); }
    }

    /// <summary>Runs <paramref name="work"/> once the tool before it is done.</summary>
    public static Task<T> Run<T>(Func<T> work, CancellationToken cancellationToken) =>
        RunAsync(() => Task.FromResult(work()), cancellationToken);
}
