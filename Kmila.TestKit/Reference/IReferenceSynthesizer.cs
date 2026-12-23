using Kmila.Frontend;

namespace Kmila.TestKit.Reference;

/// <summary>
/// The reference synthesis of one HDL language as structural Verilog — what yosys maps to LUTs for
/// <c>SimulatorBench lutcheck</c> (GHDL's <c>synth --out=verilog</c> for VHDL; in Fase 3 a
/// SystemVerilog source can go to yosys as it is). Implemented next to the language's
/// <see cref="IReferenceSimulator"/> and found through <see cref="ReferenceSimulators.SynthesizerFor"/>.
/// </summary>
public interface IReferenceSynthesizer
{
    /// <summary>Language this tool synthesizes.</summary>
    HdlLanguage Language { get; }

    /// <summary>Short tool name for messages and the oracle table's <c>n/a:&lt;tool&gt;: …</c> rows (e.g. <c>ghdl</c>).</summary>
    string ToolName { get; }

    /// <summary>
    /// The synthesis of <paramref name="top"/> from <paramref name="sources"/> (in analysis order) as Verilog, or null
    /// when the tool cannot synthesize it (a testbench, an unsupported construct); the log says why.
    /// </summary>
    Task<(string? Verilog, string Log)> SynthVerilogAsync(IReadOnlyList<string> sources, string top, CancellationToken ct = default);

    /// <summary>
    /// The synthesis of <paramref name="top"/> as a netlist of yosys's generic cells (<c>$dff</c>, <c>$adff</c>, <c>$dffe</c>…, one
    /// <c>cell</c> line each with its <c>WIDTH</c>), the form the register-count oracle reads; null when the tool cannot synthesize it.
    /// </summary>
    Task<(string? Raw, string Log)> SynthRawAsync(IReadOnlyList<string> sources, string top, CancellationToken ct = default);
}
