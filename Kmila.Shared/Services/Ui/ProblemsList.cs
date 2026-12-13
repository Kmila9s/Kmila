using Parser.Models;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// One problem of the last build: the parser's diagnostic and the line the user reads, written
/// as <c>kmila check</c> and GHDL write it (<c>file:line:col: error [code]: reason</c>).
/// </summary>
public sealed record Problem(Diagnostic Diagnostic, string File, string Text)
{
    /// <summary>The problem of <paramref name="d"/>, in its own file or else in <paramref name="file"/> (the file that was built).</summary>
    public static Problem Of(Diagnostic d, string file) => new(d, d.File ?? file, d.Format(file));

    /// <summary>The problem stops the build (an error, or a construct GHDL rejects).</summary>
    public bool IsError => Diagnostic.Severity == DiagnosticSeverity.Error;

    /// <summary>1-based line of the problem in <see cref="File"/>.</summary>
    public int Line => Diagnostic.Line;

    /// <summary>The file name the problem is in, without its folder.</summary>
    public string FileName => System.IO.Path.GetFileName(File);

    /// <summary>Where the problem is, as <c>file:line:col</c> (just the file when the position is unknown).</summary>
    public string Where => Diagnostic.PositionKnown
        ? $"{FileName}:{Diagnostic.Line}:{Diagnostic.StartColumn}"
        : FileName;
}

/// <summary>
/// The problems of the last build (UI1). Before UI1 the diagnostics only existed as Monaco
/// markers and as text in the build log; now the inline notice under the code, the timeline's
/// Problems tab and the inspector read this one list. It is a projection of
/// <see cref="ProgramBuilder.Design"/>'s diagnostics and is refreshed after every build.
/// </summary>
public sealed class ProblemsList(ProgramBuilder builder)
{
    private IReadOnlyList<Problem> _items = [];

    /// <summary>Errors first, then warnings and notes, each group in file and line order.</summary>
    public IReadOnlyList<Problem> Items => _items;

    /// <summary>How many problems stop the build.</summary>
    public int Errors => _items.Count(p => p.IsError);

    /// <summary>How many problems are warnings or notes.</summary>
    public int Warnings => _items.Count - Errors;

    /// <summary>Raised after <see cref="Items"/> changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the diagnostics of the design the builder holds now.</summary>
    public void Refresh()
    {
        var design = builder.Design;
        Show(design?.Diagnostics ?? [], design?.SourcePath ?? string.Empty);
    }

    /// <summary>
    /// Shows only <paramref name="failure"/>: a build that failed before it could load a design
    /// (an unknown library), so the builder still holds the previous design, whose problems are
    /// not this build's (UI2-B2). <paramref name="file"/> is the file that was being built.
    /// </summary>
    public void ShowFailure(Diagnostic failure, string file) => Show([failure], file);

    /// <summary>
    /// Shows <paramref name="diagnostics"/> of a load that failed before anything ran (a testbench that does not
    /// load: <c>DesignLoadException</c>, P7). <paramref name="file"/> is the file that was being loaded.
    /// </summary>
    public void ShowLoadFailure(IEnumerable<Diagnostic> diagnostics, string file) => Show(diagnostics, file);

    private void Show(IEnumerable<Diagnostic> diagnostics, string file)
    {
        _items = diagnostics
            .Select(d => Problem.Of(d, file))
            .OrderBy(p => p.IsError ? 0 : 1)
            .ThenBy(p => p.File, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Line)
            .ToList();
        Changed?.Invoke();
    }

    /// <summary>Forgets every problem (a new project was opened).</summary>
    public void Clear()
    {
        if (_items.Count == 0) return;
        _items = [];
        Changed?.Invoke();
    }

    /// <summary>The problem to show first in <paramref name="fileName"/>: its first error, else its first warning.</summary>
    public Problem? FirstIn(string? fileName) =>
        string.IsNullOrEmpty(fileName)
            ? null
            : _items.FirstOrDefault(p => string.Equals(p.FileName, System.IO.Path.GetFileName(fileName), StringComparison.OrdinalIgnoreCase));
}
