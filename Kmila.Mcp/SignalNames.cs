using Kmila.CLI.Tui;
using Kmila.Shared.Services.Agents;

namespace Kmila.Mcp;

/// <summary>
/// A signal of a run as an agent names it: its leaf, its path or as the run lists it (<see cref="SignalLookup"/>, the
/// same rule as Kmila's <c>/mcp</c>), as the run's wave.
/// </summary>
internal static class SignalNames
{
    /// <summary>The wave <paramref name="name"/> refers to; a usage error that lists the run's signals when none.</summary>
    public static WaveSignal Find(Run run, string name) =>
        SignalLookup.Find(run.Vcd, name) is { } found && run.Waves.Signals.FirstOrDefault(w => w.Name == found.DisplayPath) is { } wave
            ? wave
            : throw ToolErrors.Usage($"the run of '{run.Result.Entity}' has no signal '{name}'; it has: {string.Join(", ", run.Waves.Signals.Select(s => s.Name))}");

    /// <summary>
    /// <paramref name="assertions"/> (<c>signal@time=value</c>) with each signal as the run lists its wave, so the CLI's
    /// checker finds it (engine queue M17); the second list keeps each name as the agent gave it, to report it back.
    /// </summary>
    public static (List<string> Tokens, List<string> Given) ForChecker(Run run, IEnumerable<string> assertions)
    {
        var tokens = new List<string>();
        var given = new List<string>();
        foreach (var token in assertions)
        {
            int at = token.IndexOf('@');
            string name = at > 0 ? token[..at].Trim() : token;
            given.Add(name);
            tokens.Add(at > 0 ? Find(run, name).Name + token[at..] : token);
        }
        return (tokens, given);
    }
}
