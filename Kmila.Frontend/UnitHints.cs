using Parser.Models;

namespace Kmila.Frontend;

/// <summary>
/// The host's advice about units a design may name and a load does not have (M18): the board's <c>kmila_hw</c> in a head
/// without the board, for instance. The engine knows only that the unit is missing; the host, what to do about it.
/// </summary>
public static class UnitHints
{
    /// <summary>The diagnostics whose <see cref="Diagnostic.Subject"/> is a unit the design names and no source declares.</summary>
    private static readonly HashSet<string> MissingUnit = new(StringComparer.Ordinal) { "GHDL-UNKNOWN-UNIT", "GHDL-UNBOUND" };

    /// <summary>
    /// Appends to each diagnostic of <paramref name="diagnostics"/> about a missing unit the advice <paramref name="hints"/>
    /// has for it, its name compared by the design language's rule (<paramref name="names"/>, G45).
    /// </summary>
    public static void Apply(List<Diagnostic> diagnostics, IReadOnlyDictionary<string, string>? hints, Interpreter.Ir.IrNames names)
    {
        if (hints is not { Count: > 0 }) return;
        for (int i = 0; i < diagnostics.Count; i++)
            if (diagnostics[i] is { Subject: { } unit } d && MissingUnit.Contains(d.Code)
                && hints.FirstOrDefault(h => names.Same(h.Key, unit)).Value is { } advice)
                diagnostics[i] = d with { Message = $"{d.Message}. {advice}" };
    }
}
