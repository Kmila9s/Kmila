using Parser.Models;
using Interpreter.Engine.Models;

namespace Kmila.Frontend;

/// <summary>
/// The load of a design failed — its analysis, its elaboration, its top unit —, so nothing ran (UI queue M2): a host
/// tells it from a failure of the run and shows it as a failed compilation, with <see cref="Diagnostics"/> in its
/// problems and markers. <see cref="Exception.InnerException"/> is the failure itself; the message is its message.
/// </summary>
public sealed class DesignLoadException : Exception
{
    private DesignLoadException(string file, IReadOnlyList<Diagnostic> diagnostics, Exception failure)
        : base(failure.Message, failure)
    {
        File = file;
        Diagnostics = diagnostics;
    }

    /// <summary>The file whose load failed (the one being compiled or the testbench).</summary>
    public string File { get; }

    /// <summary>
    /// What the analysis found (warnings included) and, last, the failure as a diagnostic: at the position of the first
    /// failure in its chain that has one (an elaboration error wraps the analysis error that places it), else on line 1
    /// with <see cref="Diagnostic.PositionKnown"/> false.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// The failed load of <paramref name="file"/> (whose text, when known, places the failure's column): the analysis's
    /// <paramref name="diagnostics"/> and <paramref name="failure"/>.
    /// </summary>
    public static DesignLoadException Of(string file, string? text, IEnumerable<Diagnostic> diagnostics, Exception failure)
    {
        var placed = failure;
        for (var e = failure; e is not null; e = e.InnerException)
            if (e is ParserException or ISourcePosition) { placed = e; break; }
        var failed = Diagnostic.FromAnyException(placed, text, "LOAD-FAILED");
        failed = failed with { File = failed.File ?? file };
        // The failure once, even when the analysis listed it.
        return new DesignLoadException(file, [.. diagnostics.Where(d => d != failed), failed], failure);
    }
}
