using Interpreter.Ir;

namespace Kmila.Shared.Models;

/// <summary>
/// What one stimulus input drives (UI queue P17(2), P19(2)): an input port, or one leaf field of a record port (named
/// <c>p.lo</c>, which the stimulus builder writes into that part of the port), in the IR's neutral terms, so a design of
/// any language gets the same inputs.
/// </summary>
/// <param name="Name">The port's name, or <c>port.field.path</c> for a record's leaf.</param>
/// <param name="Kind">Its class (one logic value, a vector, a bit, an integer, a boolean, an enumeration…).</param>
/// <param name="Width">Its characters: a vector's length (what a typed value must fill).</param>
/// <param name="TypeName">Its type as declared, shown beside the name; null when the front-end does not name it.</param>
/// <param name="EnumLiterals">An enumeration's literals, the only values it takes; null for any other.</param>
/// <param name="NonNegative">An integer whose range starts at 0 or above (a natural).</param>
public sealed record StimulusTarget(string Name, IrTypeKind Kind, int Width, string? TypeName,
    IReadOnlyList<string>? EnumLiterals, bool NonNegative)
{
    /// <summary>The inputs of <paramref name="port"/>: itself, or one per leaf field when it is a record.</summary>
    public static IReadOnlyList<StimulusTarget> Of(IrSignal port) =>
        port.DeclaredType.RecordLeaves is { Count: > 0 } leaves
            ? [.. leaves.Select(leaf => new StimulusTarget($"{port.Name}.{leaf.Path}", leaf.Kind, leaf.Width, leaf.Type.Name, leaf.EnumLiterals, false))]
            : [new StimulusTarget(port.Name, port.Type, port.Width, port.DeclaredType.Name, port.EnumLiterals, port.ValueRange is { Low: >= 0 })];
}
