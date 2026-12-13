using Kmila.Shared.Models;
using Kmila.Shared.Services.Api;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services;

/// <summary>Why a «Try it» run of a lesson gave no waves, or only part of them.</summary>
public enum LessonTryFailure
{
    /// <summary>The run finished.</summary>
    None,
    /// <summary>The lesson's stimulus names a time unit that does not exist; <see cref="LessonTryResult.Detail"/> is that unit.</summary>
    BadScale,
    /// <summary>The code does not load (syntax, elaboration); <see cref="LessonTryResult.Detail"/> says what and where.</summary>
    Design,
    /// <summary>The run stopped with an error; the waves hold what was recorded before it.</summary>
    Engine,
    /// <summary>The run finished without recording any signal.</summary>
    NoSignals,
}

/// <summary>
/// The outcome of a «Try it» run: its waves (null when there are none), why it fell short, if it did, and the forms GHDL
/// rejects that ran anyway (rule 26), each as <c>file:line:column: message</c>, so a broken statement never runs silently.
/// </summary>
public sealed record LessonTryResult(WaveformData? Waves, LessonTryFailure Failure, string Detail)
{
    /// <summary>What GHDL rejects, or Kmila could not read, that ran anyway (rule 26), as <c>file:line:column: message</c>.</summary>
    public IReadOnlyList<string> Notices { get; init; } = [];
}

/// <summary>
/// Runs a lesson's sample, as the student left it in the lesson's «Try it» panel (UI1-G), with
/// the lesson's own stimulus: the same headless pipeline as the HTTP API and the CLI, over a
/// throw-away folder, so nothing is added to the student's projects.
/// </summary>
public static class LessonTryRunner
{
    /// <summary>A run longer than this is stopped (the code may have been changed into one that never ends).</summary>
    public const int WallTimeoutMs = 30_000;

    /// <summary>Simulates <paramref name="code"/> saved as <paramref name="fileName"/> with <paramref name="config"/>'s stimulus and length.</summary>
    public static async Task<LessonTryResult> RunAsync(string fileName, string code, LessonSampleConfig? config, ILogger log)
    {
        long totalNs = 0;
        if (config is not null)
        {
            if (config.TotalNs() is not { } ns) return new(null, LessonTryFailure.BadScale, config.Scale);
            totalNs = ns;
        }

        var folder = Path.Combine(Path.GetTempPath(), "kmila-try", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, Path.GetFileName(fileName)), code);
            var run = await Task.Run(() => HeadlessSimulator.RunProjectAsync(folder, new HeadlessRunOptions
            {
                TotalNs = totalNs,
                PortMoments = config?.ToPortMoments(),
                WallTimeoutMs = WallTimeoutMs,
            }));
            var waves = WaveformData.FromSignalHistory(run.History);
            // Rule 26: what GHDL rejects still runs, and the panel says so (user decision 2026-12-13).
            var notices = run.Notices.Select(n => n.Format(Path.GetFileName(fileName))).Distinct(StringComparer.Ordinal).ToList();
            LessonTryResult result = run.EngineError is { } error
                ? new(waves.Signals.Count > 0 ? waves : null, LessonTryFailure.Engine, error)
                : waves.Signals.Count > 0
                    ? new(waves, LessonTryFailure.None, string.Empty)
                    : new(null, LessonTryFailure.NoSignals, string.Empty);
            return result with { Notices = notices };
        }
        catch (Exception ex)
        {
            // The student's code did not load: the front-end's message says what and where; the stack is for the log.
            log.LogInformation(ex, "[LessonTry] {File} did not load: {Reason}", fileName, ex.Message);
            return new(null, LessonTryFailure.Design, ex.Message);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best effort: the folder sits in the system's temp folder, which the OS clears.
                log.LogInformation(ex, "[LessonTry] the temporary folder {Folder} could not be deleted; the system's temp cleanup will remove it", folder);
            }
        }
    }
}
