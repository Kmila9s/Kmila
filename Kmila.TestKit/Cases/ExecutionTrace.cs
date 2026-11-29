using System.Globalization;
using System.Text;
using Kmila.Shared.Services.Api;

namespace Kmila.TestKit.Cases;

/// <summary>
/// A run's full history as text — every recorded sample, delta cycles included, one
/// <c>signal fs delta value</c> line each, signals ordered by name. The VCD keeps only the
/// settled value of each instant; this is what changes when the order of execution within
/// a time step changes (v3.2.3 characterises it before unifying the engine's execution models).
/// </summary>
public static class ExecutionTrace
{
    /// <summary>The trace of <paramref name="run"/>.</summary>
    public static string Of(HeadlessRunResult run)
    {
        var text = new StringBuilder();
        foreach (var (signal, samples) in run.History.RawHistory.OrderBy(kv => kv.Key.Name, StringComparer.OrdinalIgnoreCase))
            foreach (var (moment, value) in samples)
                text.Append(signal.Name).Append(' ')
                    .Append((moment / 1000 * run.TickFs).ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append((moment % 1000).ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n');
        return text.ToString();
    }
}
