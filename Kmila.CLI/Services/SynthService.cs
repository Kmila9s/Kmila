using Interpreter.Synthesis;
using Kmila.CLI.Simulation;

namespace Kmila.CLI.Services;

/// <summary>The netlist of a design's top (<see cref="SynthService"/>).</summary>
/// <param name="Entity">The top's name.</param>
/// <param name="Netlist">Its cells and nets (component instances as black boxes unless the design was elaborated).</param>
public sealed record SynthResult(string Entity, Netlist Netlist);

/// <summary>
/// The core of <c>kmila synth</c> (v3.3.2 E, engine queue M13), shared by the CLI and the MCP connector: the top's
/// netlist, laid out and drawn by the caller. Nothing is printed.
/// </summary>
public static class SynthService
{
    /// <summary>
    /// The netlist of <paramref name="entity"/> (the top file's name when null). <paramref name="elaborate"/> flattens the
    /// hierarchy first; without it each instance stays a black box, as the App's schematic shows it.
    /// </summary>
    /// <exception cref="Exception">The design does not load or does not synthesize: the failure itself (report it with <c>CliError</c>).</exception>
    public static SynthResult Synthesize(string top, IReadOnlyList<string> extras, string? entity, bool elaborate)
    {
        using var loaded = DesignLoader.Load(top, extras, entity, elaborate);
        return new SynthResult(loaded.Top.Name, Synthesizer.Synthesize(loaded.Top.Design));
    }
}
