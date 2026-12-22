using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Interpreter.Engine.Models;

namespace Kmila.CLI.Simulation;

/// <summary>
/// The stimulus options of <c>kmila sim</c> as the engine takes them (v3.3.2 E, engine queue M13): clocks, initial values
/// and <c>port@time=value</c> moments. Public so another head (the MCP connector) reads them with the same rules.
/// </summary>
public static class StimulusParser
{
    /// <summary>
    /// Parses <c>--clock port[:period]</c>: the period is a time (<c>20ns</c>) or a
    /// frequency (<c>50MHz</c>); without one the system clock (<c>--clockMHZ</c>) is used.
    /// </summary>
    public static ClockSpec ParseClock(string spec)
    {
        int colon = spec.IndexOf(':');
        if (colon < 0) return new ClockSpec(spec.Trim());
        string port = spec[..colon].Trim(), period = spec[(colon + 1)..].Trim();
        if (port.Length == 0) throw new FormatException($"invalid --clock '{spec}' (use port[:20ns|:50MHz])");
        if (period.EndsWith("mhz", StringComparison.OrdinalIgnoreCase)
            && double.TryParse(period[..^3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double mhz) && mhz > 0)
            return new ClockSpec(port, 1_000.0 / mhz);
        return new ClockSpec(port, DurationParser.ParseToNs(period));
    }

    /// <summary>Parses <c>--initial port=value</c> (the port's value before time 0).</summary>
    public static KeyValuePair<string, string> ParseInitial(string token)
    {
        int eq = token.IndexOf('=');
        if (eq <= 0 || eq == token.Length - 1) throw new FormatException($"invalid --initial '{token}' (use port=value, e.g. clk=0)");
        return KeyValuePair.Create(token[..eq].Trim(), token[(eq + 1)..].Trim());
    }

    /// <summary>
    /// Turns <c>port@time=value</c> tokens into per-port, time-sorted
    /// <see cref="PortMomentConfiguration"/> entries for the stimulus builder.
    /// </summary>
    public static List<PortMomentConfiguration> BuildStimuli(IReadOnlyList<string> tokens, Interpreter.Ir.IrNames names)
    {
        var byPort = new Dictionary<string, PortMomentConfiguration>(names.Comparer);   // port names by the sources' language (G45)
        foreach (var tok in tokens)
        {
            var (port, timeNs, value) = DurationParser.ParseStimulus(tok);
            if (!byPort.TryGetValue(port, out var cfg))
                byPort[port] = cfg = new PortMomentConfiguration { PortName = port };
            cfg.Values.Add(new PortMomentValue { Time = timeNs, TimeScale = "NS", Value = value });
        }
        foreach (var cfg in byPort.Values)
            cfg.Values.Sort((a, b) => a.Time.CompareTo(b.Time));
        return byPort.Values.ToList();
    }
}
