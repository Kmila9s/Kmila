using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Api;

/// <summary>
/// An API request's port moments in the stimulus builder's shape (v3.3.2 E, engine queue M13): one entry per port, its
/// values in time order. Shared by the HTTP API, the CLI's headless path and the App's agent workspace.
/// </summary>
public static class PortMoments
{
    /// <summary>
    /// The request's (port, time, value) tuples grouped by port. Port names group by the request's language (G45); a
    /// request that names none is read before its language is inferred from the sources, so its names group ignoring
    /// case, as a VCD of unknown language does (<see cref="Vcd.VcdReader.Parse"/>), and the stimulus builder resolves each.
    /// </summary>
    public static List<PortMomentConfiguration>? From(List<ApiPortMoment> raw, Interpreter.Ir.IrNames? names)
    {
        if (raw == null || raw.Count == 0) return null;

        // Group flat (port, t, value) tuples into the nested shape the
        // StimulusBuilder expects.
        var grouped = raw
            .Where(m => !string.IsNullOrEmpty(m.Port))
            .GroupBy(m => m.Port, (names ?? Interpreter.Ir.IrNames.CaseInsensitive).Comparer)
            .Select(g => new PortMomentConfiguration
            {
                PortName = g.Key,
                Values = g.OrderBy(v => v.Time)
                          .Select(v => new PortMomentValue
                          {
                              Time      = v.Time,
                              TimeScale = string.IsNullOrEmpty(v.Scale) ? "NS" : v.Scale.ToUpperInvariant(),
                              Value     = v.Value ?? string.Empty,
                          })
                          .ToList()
            })
            .ToList();

        return grouped.Count > 0 ? grouped : null;
    }
}
