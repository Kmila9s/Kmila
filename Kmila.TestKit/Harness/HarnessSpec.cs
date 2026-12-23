using Interpreter.Ir;
using Interpreter.Engine.Models;

namespace Kmila.TestKit.Harness;

/// <summary>A DUT port as the harness drives or observes it: name, width and whether it is a vector.</summary>
public sealed record HarnessPort(string Name, int Width, bool IsVector)
{
    /// <summary>
    /// The port's type mark as the DUT declares it (<see cref="IrSignal.DeclaredType"/>, v3.3.1 B): the harness declares
    /// its signal with it. Null when unknown: the harness then reads the port as <c>std_logic</c>/<c>std_logic_vector</c>.
    /// </summary>
    public string? Mark { get; init; }

    /// <summary>The port's class (<see cref="IrSignal.Type"/>, v3.3.2 F); null when unknown (the harness reads it from <see cref="Mark"/>).</summary>
    public IrTypeKind? Kind { get; init; }

    /// <summary>The package that declares the port's type (<see cref="IrType.Origin"/>): the harness makes the type visible with it.</summary>
    public string? Origin { get; init; }

    /// <summary>The literals of an enumerated port, in position order.</summary>
    public IReadOnlyList<string>? EnumLiterals { get; init; }

    /// <summary>The leaves of a record port (<see cref="IrType.RecordLeaves"/>): how its value's characters split into fields.</summary>
    public IReadOnlyList<IrRecordLeaf>? Leaves { get; init; }

    /// <summary>For an array of vectors (<see cref="IrTypeKind.Array"/>), the characters of one element; 0 otherwise.</summary>
    public int ElementWidth { get; init; }

    /// <summary>For an array, its declared range (the indices of its elements, in order); null when unknown.</summary>
    public IrRange? Range { get; init; }

    /// <summary>True for a port the DUT drives (<c>out</c>, <c>inout</c>, <c>buffer</c>): the harness observes it.</summary>
    public bool IsOutput { get; init; }
}

/// <summary>A clock the harness toggles: initial level at t=0, then every half period (fs).</summary>
public sealed record HarnessClock(string Port, ulong HalfPeriodFs, bool InitialHigh);

/// <summary>An input value applied at an absolute time in fs (events need not be ordered).</summary>
public sealed record HarnessEvent(ulong TimeFs, string Port, string Value);

/// <summary>
/// Language-neutral description of a testbench that reproduces one Kmila run on
/// another simulator: the DUT's ports, clocks, timed input values, initial
/// values (before t=0) and the run length. Built from the very
/// <see cref="SimulationConfig"/> Kmila executes (<see cref="From"/>), so both
/// simulators see the same stimulus by construction.
/// </summary>
public sealed record HarnessSpec(
    string Top,
    IReadOnlyList<HarnessPort> Ports,
    IReadOnlyList<HarnessClock> Clocks,
    IReadOnlyList<HarnessEvent> Events,
    IReadOnlyDictionary<string, string> Initials,
    ulong DurationFs)
{
    /// <summary>The harness for <paramref name="config"/>: its design's ports, clocks, inputs and length.</summary>
    public static HarnessSpec From(SimulationConfig config)
    {
        if (config.Stimuli.Any(s => s.Part is not null))
            throw new NotSupportedException("harness: stimulus on part of a port (v(3), p.f) is not reproduced");
        return new HarnessSpec(
            config.Design.Name,
            config.Design.Ports.Select(p => new HarnessPort(p.Name, Math.Max(1, p.Width),
                p.Type == IrTypeKind.LogicVector || p.Width > 1)
            {
                Mark = p.DeclaredType.Name,
                Kind = p.Type,
                Origin = p.DeclaredType.Origin,
                EnumLiterals = p.EnumLiterals,
                Leaves = p.DeclaredType.RecordLeaves,
                ElementWidth = p.ElementWidth,
                Range = p.Range,
                IsOutput = p.PortMode is not IrPortMode.In,
            }).ToList(),
            config.Clocks.Select(c => new HarnessClock(c.Signal.Name, c.HalfPeriodFs, c.InitialHigh)).ToList(),
            config.Stimuli.Select(s => new HarnessEvent(s.AtFs, s.Signal.Name, s.Value.ToString())).ToList(),
            config.PortInitials.ToDictionary(s => s.Signal.Name, s => s.Value.ToString(), config.Design.Names.Comparer),
            config.DurationFs);
    }
}
