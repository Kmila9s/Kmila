using Kmila.Shared.Services.Api;

namespace Kmila.TestKit.Runners;

/// <summary>
/// Kmila in this process: a <see cref="SandboxProjectStore"/> under
/// <c>%TEMP%/kmila-bench/sandbox</c> and <see cref="HeadlessSimulator.RunAsync"/>,
/// exactly what the HTTP endpoint calls — so both runners produce the same VCD
/// without a server.
/// </summary>
public sealed class InProcessKmilaRunner : IKmilaRunner
{
    private readonly SandboxProjectStore _store = new(Path.Combine(Path.GetTempPath(), "kmila-bench", "sandbox"));
    private readonly bool _keep;

    /// <summary>Creates the runner; with <paramref name="keep"/> the sandbox projects are left on disk.</summary>
    public InProcessKmilaRunner(bool keep = false) { _keep = keep; }

    /// <inheritdoc />
    public Task<SimulateResponse> SimulateAsync(IReadOnlyList<SourceFile> sources, SimulateRequest request, CancellationToken ct = default) =>
        InSandboxAsync(sources, request, (sim, r) => sim.RunAsync(r));

    /// <summary>
    /// Runs <paramref name="request"/> over <paramref name="sources"/> and returns the live run
    /// (its full <see cref="Interpreter.Services.SignalHistory"/>, not only the VCD).
    /// </summary>
    public Task<HeadlessRunResult> RunAsync(IReadOnlyList<SourceFile> sources, SimulateRequest request) =>
        InSandboxAsync(sources, request, (sim, r) => sim.RunRequestAsync(r));

    private async Task<T> InSandboxAsync<T>(IReadOnlyList<SourceFile> sources, SimulateRequest request,
        Func<HeadlessSimulator, SimulateRequest, Task<T>> run)
    {
        var project = _store.Create(null, _keep);
        try
        {
            foreach (var f in sources) project.WriteFile(f.Name, f.Content);
            request.ProjectId = project.Id;
            return await run(new HeadlessSimulator(_store), request);
        }
        finally
        {
            if (!_keep) _store.Delete(project.Id);
        }
    }
}
