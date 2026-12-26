using System.Diagnostics;
using Kmila.Frontend;
using Kmila.Shared.Models;
using Kmila.Shared.Models.Practice;
using Microsoft.Extensions.Logging;
using Interpreter.Engine;

namespace Kmila.Shared.Services.Practice;

/// <summary>
/// Phase 0 grader. For each test case it (a) simulates the canonical
/// <see cref="PracticeVariant.Solution"/> of the attempt's language to compute the expected
/// waveform on first use (cached for the service lifetime), and (b)
/// simulates the candidate's code, then diffs the listed output ports at the
/// configured sample times.
/// </summary>
/// <remarks>
/// Each grade owns its own <see cref="ProgramBuilder"/> instance (its own load and progress reporter), so
/// grades run concurrently with each other and with the student's open Editor (v3.2.7 C7c: no lock).
/// </remarks>
public class PracticeEvaluator
{
    private readonly ILogger _logger;
    // Expected waveforms by exercise|language|test. Two grades that miss at once both simulate the solution
    // (deterministic: the same waveform) and either one is kept.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, WaveformData> _expectedCache = new();

    /// <summary>Creates a new <see cref="PracticeEvaluator"/>.</summary>
    /// <param name="logger">Optional logger; a null logger is used when omitted.</param>
    public PracticeEvaluator(ILogger<PracticeEvaluator>? logger = null)
    {
        _logger = (ILogger?)logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
    }

    /// <summary>Grades candidate code against an exercise by diffing its simulated output against the canonical solution.</summary>
    /// <param name="exercise">The exercise, including the canonical solution and test cases.</param>
    /// <param name="language">HDL language of the attempt; selects the exercise variant.</param>
    /// <param name="candidateCode">The student's submitted code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A verdict summarizing per-test results and overall pass/fail.</returns>
    public async Task<PracticeAttemptVerdict> GradeAsync(PracticeExercise exercise, HdlLanguage language, string candidateCode, CancellationToken ct = default)
    {
        var variant = exercise.Variant(language);
        var totalSw = Stopwatch.StartNew();
        long buildMs = 0;
        var results = new List<PracticeTestResult>();
        // Rule 26: forms GHDL rejects in the student's design; the attempt is graded by behaviour and shows them.
        var notices = new SortedSet<string>(StringComparer.Ordinal);

        // Modality-aware code transformation. For FillGap exercises only the
        // text between the BEGIN_EDIT and END_EDIT marker lines (in whatever
        // comment syntax the language uses) in the user's buffer is
        // accepted: we splice that region into the canonical starter and
        // grade the spliced version. Anything the user typed outside the
        // markers (paste, devtools tampering, accidental edits to the locked
        // scaffold) is silently discarded — the visual lock in Monaco is a
        // hint, this is the actual enforcement.
        var graderInput = exercise.Modality == PracticeModality.FillGap
            ? SpliceFillGap(variant.Starter, candidateCode)
            : candidateCode;

        // ── 1. Run the candidate against every test case. We build once
        // (Parser-stage cost) but each test is its own RunSimulationAsync.
        // Build failures short-circuit with a BuildError verdict.
        string? buildErrorMsg = null;
        string? buildErrorDetail = null;

        foreach (var test in exercise.TestCases)
        {
            ct.ThrowIfCancellationRequested();

            // Generate (or fetch cached) expected waveform from the canonical solution.
            WaveformData? expected;
            try
            {
                expected = await GetExpectedAsync(exercise, language, test, ct);
            }
            // A cancelled grading (the page's time limit) is not a failed expected waveform: it reaches the caller.
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "[Practice] Expected generation failed for {Ex}/{Tc}", exercise.Id, test.Id);
                results.Add(new PracticeTestResult(
                    TestCaseId: test.Id,
                    Passed: false,
                    ErrorClass: "expected-generation",
                    FirstMismatchSignal: null,
                    FirstMismatchTimeNs: null,
                    ExpectedAtMismatch: null,
                    ActualAtMismatch: null,
                    MismatchCount: 0,
                    SimulationDurationMs: 0));
                continue;
            }

            if (expected == null)
            {
                results.Add(new PracticeTestResult(
                    test.Id, false, "expected-empty",
                    null, null, null, null, 0, 0));
                continue;
            }

            // Simulate the candidate.
            var sw = Stopwatch.StartNew();
            WaveformData? actual = null;
            string? errorClass = null;
            try
            {
                actual = await SimulateAsync(graderInput, language, test, ct, notices);
            }
            catch (BuildPhaseException bex)
            {
                buildErrorMsg = bex.Message;
                buildErrorDetail = bex.Detail;
                errorClass = "build";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Practice] Candidate sim threw on {Ex}/{Tc}", exercise.Id, test.Id);
                errorClass = "runtime";
            }
            sw.Stop();

            if (errorClass != null || actual == null)
            {
                results.Add(new PracticeTestResult(
                    test.Id, false, errorClass ?? "no-output",
                    null, null, null, null, 0, sw.ElapsedMilliseconds));

                // Build errors are fatal across all tests — short-circuit.
                if (errorClass == "build") break;
                continue;
            }

            results.Add(Compare(test.Id, expected, actual, exercise.OutputPortsToCompare, exercise.GradedInstantsNs(test), sw.ElapsedMilliseconds));
        }

        totalSw.Stop();

        PracticeVerdictKind kind;
        if (buildErrorMsg != null)              kind = PracticeVerdictKind.BuildError;
        else if (results.Count == 0)            kind = PracticeVerdictKind.RuntimeError;
        else if (results.All(r => r.Passed))    kind = PracticeVerdictKind.Solved;
        else if (results.Any(r => r.ErrorClass == "runtime")) kind = PracticeVerdictKind.RuntimeError;
        else                                    kind = PracticeVerdictKind.WrongAnswer;

        return new PracticeAttemptVerdict(
            Kind: kind,
            ExerciseId: exercise.Id,
            SubmittedAt: DateTime.UtcNow,
            BuildDurationMs: buildMs,
            TotalDurationMs: totalSw.ElapsedMilliseconds,
            BuildErrorMessage: buildErrorMsg,
            BuildErrorDetail: buildErrorDetail,
            TestResults: results,
            Notices: [.. notices]);
    }

    private async Task<WaveformData?> GetExpectedAsync(PracticeExercise ex, HdlLanguage language, PracticeTestCase test, CancellationToken ct)
    {
        var key = $"{ex.Id}|{language.Id}|{test.Id}";
        if (_expectedCache.TryGetValue(key, out var cached)) return cached;

        var produced = await SimulateAsync(ex.Variant(language).Solution, language, test, ct);
        if (produced != null) _expectedCache[key] = produced;
        return produced;
    }

    /// <summary>
    /// Writes <paramref name="source"/> to a temp file named after
    /// <paramref name="language"/>'s primary extension, builds it with a
    /// fresh <see cref="ProgramBuilder"/>, runs the simulation, and returns
    /// the resulting <see cref="WaveformData"/>. Throws
    /// <see cref="BuildPhaseException"/> if the parse/build phase fails so
    /// callers can distinguish those from runtime simulation errors.
    /// </summary>
    /// <summary>
    /// Awaits <paramref name="run"/>; when <paramref name="ct"/> fires (the page's time limit), stops the runner and waits for
    /// it to end before throwing, so a design that never ends does not keep a server core busy after the verdict. The runner
    /// forgets a stop asked before it started, so the stop is asked again until the run has ended.
    /// </summary>
    private static async Task StopOnCancelAsync(ProgramBuilder builder, Task run, CancellationToken ct)
    {
        while (!run.IsCompleted)
        {
            try { await run.WaitAsync(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                builder.StopTimer();
                await Task.WhenAny(run, Task.Delay(100, CancellationToken.None));
            }
        }
        ct.ThrowIfCancellationRequested();
    }

    private async Task<WaveformData?> SimulateAsync(string source, HdlLanguage language, PracticeTestCase test, CancellationToken ct,
        ISet<string>? notices = null)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "kmila-practice", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var fileName = "design" + language.PrimaryExtension;
        var filePath = Path.Combine(tempDir, fileName);
        try
        {
            await File.WriteAllTextAsync(filePath, source, ct);

            using var builder = new ProgramBuilder();
            var project = new Project { Name = "PracticeRun", BasePath = tempDir };
            var pf = new ProjectFile
            {
                FileName = fileName,
                DirectoryPath = string.Empty,
                Content = source,
                Project = project,
            };

            // Build phase. Map any throw into a BuildPhaseException so we can
            // surface it as a build-error verdict rather than a generic runtime fail.
            string? buildError = null;
            string? buildDetail = null;
            void OnErr(string msg, string? det) { buildError ??= msg; buildDetail ??= det; }
            builder.OnBuildError += OnErr;
            try
            {
                if (!await builder.BuildAsync(pf, ct))
                    throw new BuildPhaseException(buildError ?? $"\"{fileName}\" did not build (no error was reported)", buildDetail);
            }
            catch (BuildPhaseException) { throw; }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Where and why, as `kmila check` says it; the original stays as the inner exception.
                throw new BuildPhaseException(Parser.Models.Diagnostic.Describe(ex, fileName), buildDetail ?? buildError, ex);
            }
            finally
            {
                builder.OnBuildError -= OnErr;
            }
            foreach (var notice in builder.Design?.Unit?.Diagnostics.Where(d => d.GhdlRejects) ?? [])
                notices?.Add(notice.Format(fileName));

            // Runner completion. ProgramBuilder fires its events synchronously
            // from inside SimulationRunner.OnSimulationEnded — `OnSimulationEnded`
            // first, then `OnSimulationCompleted` (only if a history with
            // samples exists). We must NOT subscribe to `OnSimulationEnded` for
            // early completion: doing so races OnDone and would set the tcs to
            // null before the history ever arrives.
            //
            // Strategy: wait for RunSimulationAsync to return — by then both
            // events have fired. If tcs is set we have history; otherwise the
            // run produced none and we return null.
            var tcs = new TaskCompletionSource<SignalHistory?>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnDone(SignalHistory h) => tcs.TrySetResult(h);
            void OnRuntimeErr(string msg, string? det)
            {
                // Surface the runner's *detail* — it's the line that names the
                // VHDL construct or signal that actually failed. Without this
                // the verdict shows only the generic title "Simulation error",
                // which makes diagnosing impossible. Format as a single string
                // since the verdict UI takes only an error message.
                if (!tcs.Task.IsCompleted)
                {
                    var combined = string.IsNullOrEmpty(det) ? msg : $"{msg}: {det}";
                    tcs.TrySetException(new InvalidOperationException(combined));
                }
            }

            void OnEngineErr(string msg) => OnRuntimeErr("Simulation error", msg);

            builder.OnSimulationCompleted += OnDone;
            builder.OnBuildError += OnRuntimeErr;
            builder.OnSimulationError += OnEngineErr;

            try
            {
                using var reg = ct.Register(() => tcs.TrySetCanceled(ct));

                // Wrap RunSimulationAsync in Task.Run so a synchronous portion
                // of the runner can't block this thread. Capture exceptions
                // into the tcs so they propagate to the awaiter.
                var runTask = Task.Run(async () =>
                {
                    try
                    {
                        await builder.RunSimulationAsync(test.Inputs, test.DurationNs, test.SystemClockMhz);
                    }
                    catch (Exception runEx)
                    {
                        if (!tcs.Task.IsCompleted) tcs.TrySetException(runEx);
                    }
                }, ct);

                // Wait for the runner to finish. ProgramBuilder's events fire
                // synchronously inside the runner before this await returns.
                await StopOnCancelAsync(builder, runTask, ct);

                // No history was produced → report as null so the caller
                // surfaces a runtime/empty-output verdict instead of hanging.
                if (!tcs.Task.IsCompleted)
                {
                    // Diagnostic — the no-waveform case is the validator's
                    // dominant failure mode. Snapshot what the engine *did*
                    // record (signals tracked, sample count) before we
                    // forfeit the run, so /logs shows the actual gap.
                    var diag = builder.SimulationHistory;
                    var trackedCount = 0;
                    var totalSamples = 0L;
                    try
                    {
                        if (diag != null)
                        {
                            trackedCount = diag.GetTrackedSignals()?.Count ?? 0;
                            totalSamples = diag.TotalSamples;
                        }
                    }
                    catch (Exception diagEx)
                    {
                        // The warning below is still logged, without the sample counts.
                        _logger.LogDebug(diagEx, "[PracticeEvaluator] the trace counts for the diagnostic could not be read: {Reason}", diagEx.Message);
                    }
                    _logger.LogWarning(
                        "[Practice] Sim ended without history for test {Tc}: tracked-signals={Sigs}, total-samples={Samples}, history-null={NullHist}",
                        test.Id, trackedCount, totalSamples, diag == null);
                    tcs.TrySetResult(null);
                }

                var history = await tcs.Task;
                if (history == null) return null;
                return WaveformData.FromSignalHistory(history);
            }
            finally
            {
                builder.OnSimulationCompleted -= OnDone;
                builder.OnBuildError -= OnRuntimeErr;
                builder.OnSimulationError -= OnEngineErr;
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A leftover temporary folder; the OS cleans its temp directory.
                _logger.LogDebug(ex, "[PracticeEvaluator] the temporary folder {Dir} was not deleted: {Reason}", tempDir, ex.Message);
            }
        }
    }

    /// <summary>
    /// Compares actual to expected on the listed output ports at the graded
    /// instants (<see cref="PracticeExercise.GradedInstantsNs"/>).
    /// </summary>
    private static PracticeTestResult Compare(
        string testId,
        WaveformData expected,
        WaveformData actual,
        IReadOnlyList<string> outputPorts,
        IReadOnlyList<long> times,
        long simMs)
    {
        int mismatches = 0;
        string? firstSig = null;
        long? firstNs = null;
        string? expVal = null;
        string? actVal = null;

        foreach (var port in outputPorts)
        {
            var expSig = expected.Signals.FirstOrDefault(s => expected.Names.Same(s.Name, port));
            var actSig = actual.Signals.FirstOrDefault(s => actual.Names.Same(s.Name, port));

            if (expSig == null || actSig == null)
            {
                mismatches++;
                firstSig ??= port;
                firstNs ??= 0;
                expVal ??= expSig == null ? "(missing)" : "(present)";
                actVal ??= actSig == null ? "(missing)" : "(present)";
                continue;
            }

            // An enumeration has no chart number (its Value is null): it is graded by its literal,
            // case-insensitive as VHDL identifiers are (user decision 2026-12-13).
            bool byLiteral = expSig.IsEnum || actSig.IsEnum;
            foreach (var t in times)
            {
                // Each sample time is read at the end of its nanosecond (the deltas of that ns settled).
                var e = expSig.ValueAtFs(WaveformData.EndOfNs(t));
                var a = actSig.ValueAtFs(WaveformData.EndOfNs(t));
                if (!SamplesEqual(e, a, byLiteral))
                {
                    mismatches++;
                    if (firstSig == null)
                    {
                        firstSig = port;
                        firstNs = t;
                        expVal = FormatValue(e, expSig);
                        actVal = FormatValue(a, actSig);
                    }
                }
            }
        }

        return new PracticeTestResult(
            TestCaseId: testId,
            Passed: mismatches == 0,
            ErrorClass: mismatches == 0 ? null : "value-mismatch",
            FirstMismatchSignal: firstSig,
            FirstMismatchTimeNs: firstNs,
            ExpectedAtMismatch: expVal,
            ActualAtMismatch: actVal,
            MismatchCount: mismatches,
            SimulationDurationMs: simMs);
    }

    /// <summary>
    /// Two samples taken once every event of the graded nanosecond has happened (<see cref="WaveformSignal.ValueAtNs"/>):
    /// equal values, and for an enumeration (<paramref name="byLiteral"/>) also the same literal.
    /// </summary>
    private static bool SamplesEqual((double? Value, string? Label) a, (double? Value, string? Label) b, bool byLiteral)
        => ValuesEqual(a.Value, b.Value)
           && (!byLiteral || string.Equals(a.Label, b.Label, StringComparison.OrdinalIgnoreCase));

    private static bool ValuesEqual(double? a, double? b)
    {
        if (!a.HasValue && !b.HasValue) return true;
        if (a.HasValue != b.HasValue) return false;
        return Math.Abs(a!.Value - b!.Value) < 1e-9;
    }

    private static string FormatValue((double? Value, string? Label) sample, WaveformSignal sig)
    {
        if (sig.IsEnum) return sample.Label ?? "U";
        var v = sample.Value;
        if (!v.HasValue) return "U";
        if (sig.DataType == "std_logic") return ((int)Math.Round(v.Value)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $"{(long)Math.Round(v.Value)} (0x{(long)Math.Round(v.Value):X})";
    }

    /// <summary>
    /// Internal sentinel exception raised when the build phase of a practice grade
    /// fails. Carries optional <see cref="Detail"/> with a parser/synthesis trace
    /// so the caller can render a richer <see cref="PracticeVerdictKind.BuildError"/>.
    /// </summary>
    private sealed class BuildPhaseException : Exception
    {
        /// <summary>Optional detailed error trace (parser output, stack snippet, …).</summary>
        public string? Detail { get; }
        /// <summary>Creates a build-phase exception with a summary message and optional detailed trace.</summary>
        public BuildPhaseException(string message, string? detail, Exception? inner = null) : base(message, inner) { Detail = detail; }
    }

    /// <summary>
    /// For FillGap exercises: extract the text between <c>-- BEGIN_EDIT</c>
    /// and <c>-- END_EDIT</c> markers in the user's submission and splice
    /// it into the canonical starter at the equivalent location. Anything
    /// the user wrote outside the markers is discarded.
    /// </summary>
    /// <remarks>
    /// Marker matching is case-insensitive and whitespace-tolerant — the
    /// student can have any indentation before the marker and any text
    /// after it on the same line. If either side is missing markers we
    /// fall back to the candidate as-is so the grader still produces a
    /// build/sim error with a meaningful diagnostic instead of silently
    /// erasing the user's work.
    /// </remarks>
    internal static string SpliceFillGap(string starter, string candidate)
    {
        var (sBegin, sEnd) = FindEditMarkers(starter);
        if (sBegin < 0 || sEnd < 0 || sEnd <= sBegin) return candidate;

        var (cBegin, cEnd) = FindEditMarkers(candidate);
        if (cBegin < 0 || cEnd < 0 || cEnd <= cBegin) return candidate;

        // Text BETWEEN the marker lines (exclusive) on each side.
        var userBlock = candidate.Substring(cBegin, cEnd - cBegin);

        return starter.Substring(0, sBegin)
             + userBlock
             + starter.Substring(sEnd);
    }

    /// <summary>
    /// Returns the (begin, end) char offsets representing the text BETWEEN
    /// the marker lines — i.e. begin = char-index just after the newline
    /// terminating the BEGIN_EDIT line, end = char-index of the first
    /// character of the END_EDIT line. Returns (-1, -1) if either marker
    /// is missing.
    /// </summary>
    private static (int begin, int end) FindEditMarkers(string source)
    {
        if (string.IsNullOrEmpty(source)) return (-1, -1);

        int beginIdx = IndexOfMarkerLine(source, "BEGIN_EDIT");
        if (beginIdx < 0) return (-1, -1);
        int afterBeginNewline = IndexOfNextLineStart(source, beginIdx);

        int endIdx = IndexOfMarkerLine(source, "END_EDIT", searchFrom: afterBeginNewline);
        if (endIdx < 0) return (-1, -1);

        return (afterBeginNewline, endIdx);
    }

    /// <summary>Find the start-of-line index for the line that contains the marker token. Case-insensitive.</summary>
    private static int IndexOfMarkerLine(string source, string token, int searchFrom = 0)
    {
        int idx = source.IndexOf(token, searchFrom, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return -1;
        // Walk back to the start of that line.
        int lineStart = idx;
        while (lineStart > 0 && source[lineStart - 1] != '\n') lineStart--;
        return lineStart;
    }

    private static int IndexOfNextLineStart(string source, int from)
    {
        int nl = source.IndexOf('\n', from);
        return nl < 0 ? source.Length : nl + 1;
    }
}
