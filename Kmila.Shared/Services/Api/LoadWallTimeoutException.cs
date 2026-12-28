using Kmila.Frontend;

namespace Kmila.Shared.Services.Api;

/// <summary>
/// A run's wall-clock limit (<see cref="HeadlessRunOptions.WallTimeoutMs"/>) ran out before its design finished loading. A host tells
/// it apart by its type (a stop at the limit, not an error of the design); its message says which limit, where and why (rule 25).
/// A limit reached during the run itself does not throw: the run stops with what it recorded.
/// </summary>
public sealed class LoadWallTimeoutException : InvalidOperationException
{
    /// <summary>A load stopped at <paramref name="limitMs"/> while at <paramref name="stage"/> (null when the front-end does not say).</summary>
    public LoadWallTimeoutException(int limitMs, LoadStage? stage, OperationCanceledException inner)
        : base(Describe(limitMs, stage), inner)
    {
        LimitMs = limitMs;
        Stage = stage;
    }

    /// <summary>The run's wall-clock limit, in milliseconds.</summary>
    public int LimitMs { get; }

    /// <summary>The stage of the load the limit stopped (how far it got); null when the front-end does not report it.</summary>
    public LoadStage? Stage { get; }

    private static string Describe(int limitMs, LoadStage? stage) =>
        $"the design did not finish loading within the run's wall-clock limit of {limitMs} ms" +
        (stage is { } s ? $" (it was at its {s.Describe()} stage)" : "") +
        ". The usual cause is a hierarchy or generate that makes more copies than can be elaborated in that time (each level " +
        "that instantiates the next several times multiplies them): reduce the fan-out or the depth, or raise the limit";
}
