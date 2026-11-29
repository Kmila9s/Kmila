using Interpreter.Ir;
using Interpreter.Models;
using Interpreter.Services;
using Kmila.Shared.Models;

namespace Kmila.Shared.Services;

/// <summary>
/// Converts UI-level port moment configurations into a SimulationConfig
/// that SimulationRunner can execute.
/// </summary>
public static class StimulusBuilder
{
    /// <summary>
    /// Builds a SimulationConfig from UI parameters.
    /// </summary>
    /// <param name="design">The design to simulate (<see cref="Kmila.Frontend.DesignResult.Ir"/>).</param>
    /// <param name="portMoments">Port moment configurations from the UI (may be null).</param>
    /// <param name="duration">Total simulation duration.</param>
    /// <param name="systemClockMhz">Effective system clock frequency (MHz) for this run.</param>
    /// <param name="options">Clocks, port initial values and initial-value policy (null: propose the clock by name, LRM).</param>
    /// <returns>A fully configured <see cref="SimulationConfig"/> ready for execution by SimulationRunner.</returns>
    public static SimulationConfig BuildConfig(
        IrDesign design,
        List<PortMomentConfiguration>? portMoments,
        TimeSpan duration,
        int systemClockMhz = 50,
        StimulusOptions? options = null)
        => BuildConfigNs(design, portMoments,
            totalNs: (long)Math.Round(duration.TotalSeconds * 1e9),
            systemClockMhz: systemClockMhz,
            options: options);

    /// <summary>
    /// Direct nanosecond-precision overload for callers that need sub-100ns
    /// durations (the API/SimulatorBench). TimeSpan ticks are 100ns, so the
    /// regular <see cref="BuildConfig"/> rounds anything under 100ns to 0
    /// and silently truncates the run.
    /// </summary>
    public static SimulationConfig BuildConfigNs(
        IrDesign design,
        List<PortMomentConfiguration>? portMoments,
        long totalNs,
        int systemClockMhz = 50,
        StimulusOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(design);

        // Stimuli and clock edges, in femtoseconds (exact: the engine has no tick to round to).
        var timedStimuli = new List<(long Fs, IrSignal Signal, string Value, IrPath? Part)>();
        var clockSpecs = new List<(IrSignal Port, long HalfFs, bool InitialHigh)>();

        if (portMoments != null)
        {
            foreach (var pm in portMoments)
            {
                if (string.IsNullOrEmpty(pm.PortName)) continue;
                // A port name with selectors (`p.lo`, `v(3)`) drives that part of the port.
                if (design.ResolvePort(pm.PortName) is not { } target) continue;
                var (signal, part) = target;

                if (pm.Values == null || pm.Values.Count == 0)
                    continue;

                // Clock-marker rows (TimeScale == "CLK") are a legacy format
                // from when students configured clocks manually. We no longer
                // expose that UI — a system clock is always auto-injected
                // below from the FPGA/override frequency. Silently skip so
                // saved lessons that still carry CLK markers don't double
                // the clock or produce noisy stimulus events.
                var firstVal = pm.Values[0];
                if (firstVal.TimeScale.Equals("CLK", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Stimulus events: each PortMomentValue is a (time, value) pair.
                // SimulationRunner now applies tick-0 events naturally so we
                // no longer pre-seed signal.Value here.
                foreach (var pmv in pm.Values)
                    timedStimuli.Add((FsOf(pmv.Time, pmv.TimeScale), signal, pmv.Value, part));
            }
        }

        // Clocks: the declared ones, or (null) the clock-named port proposed at the
        // system frequency — unless the caller already drives that port (e.g. the
        // bench feeding clk transitions taken from a GHDL VCD).
        if (systemClockMhz <= 0) systemClockMhz = 50;
        double systemPeriodNs = 1_000.0 / systemClockMhz;
        timedStimuli.RemoveAll(st => string.Equals(st.Value, "CLOCK", StringComparison.OrdinalIgnoreCase));
        IEnumerable<ClockSpec> declared = options?.Clocks
            ?? (ClockPortPolicy.Suggest(design) is { } suggested && !timedStimuli.Any(st => ReferenceEquals(st.Signal, suggested))
                ? [new ClockSpec(suggested.Name, systemPeriodNs)]
                : []);
        foreach (var spec in declared)
        {
            var port = (design.ResolvePort(spec.Port) is { Part: null, Port: { PortMode: IrPortMode.In or IrPortMode.InOut } clockPort } ? clockPort : null)
                ?? throw new InvalidOperationException($"clock \"{spec.Port}\" is not an input port of {design.Name}");
            double halfPeriodNs = (spec.PeriodNs > 0 ? spec.PeriodNs : systemPeriodNs) / 2.0;
            clockSpecs.Add((port, Math.Max(1, (long)Math.Round(halfPeriodNs * PhysicalTime.FsPerNs)), spec.InitialHigh));
        }

        // Femtoseconds in an unsigned 64-bit count: about 5.1 hours of simulated time.
        if (totalNs > (long)(ulong.MaxValue / (ulong)PhysicalTime.FsPerNs) || totalNs < 0)
            throw new InvalidOperationException($"a run of {totalNs} ns exceeds the engine's time range (about 5 hours)");
        ulong durationFs = Math.Max(1UL, (ulong)totalNs * (ulong)PhysicalTime.FsPerNs);

        var stimuli = timedStimuli
            .Select(st => new StimulusEvent { AtFs = (ulong)Math.Max(0, st.Fs), Signal = st.Signal, Value = st.Value, Part = st.Part })
            .OrderBy(st => st.AtFs)
            .ToList();
        var clocks = clockSpecs
            .Select(c => new ClockConfig { Signal = c.Port, HalfPeriodFs = (ulong)c.HalfFs, InitialHigh = c.InitialHigh })
            .ToList();

        // Initial values of input ports (the actual's initial value in a testbench).
        var portInitials = new List<StimulusEvent>();
        foreach (var (name, value) in options?.PortInitials ?? [])
        {
            if (design.ResolvePort(name) is not { } target)
                throw new InvalidOperationException($"initial value for unknown port \"{name}\"");
            portInitials.Add(new StimulusEvent { Signal = target.Port, Value = value, Part = target.Part });
        }

        return new SimulationConfig
        {
            Design = design,
            DurationFs = durationFs,
            Clocks = clocks,
            Stimuli = stimuli,
            PortInitials = portInitials,
            InitialValues = options?.InitialValues ?? InitialValuePolicy.Lrm,
        };
    }

    /// <summary>The time <paramref name="time"/> <paramref name="timeScale"/> (NS, US, MS, S, M, H; NS by default) in femtoseconds.</summary>
    private static long FsOf(int time, string timeScale) =>
        time * PhysicalTime.UnitFs[timeScale.ToUpperInvariant() switch
        {
            "US" => "us", "MS" => "ms", "S" => "sec", "M" => "min", "H" => "hr",
            _ => "ns",
        }];
}
