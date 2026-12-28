using System.Text.RegularExpressions;
using LibraryCompiler.Repositories;
using LibraryCompiler.Services;
using Parser.Models;
using Interpreter.Vhdl.Analysis;
using Interpreter.Vhdl.Models;

namespace Kmila.Frontend;

/// <summary>
/// Resolves the VHDL <c>library</c>/<c>use</c> clauses of a design through the
/// <see cref="LibraryCompiler.Services.LibraryCompiler"/> and seeds the compiled
/// symbols (functions/procedures into <see cref="FunctionRegistry"/>, types into
/// <see cref="Parser.Services.UserTypeRegistry"/>) so the parser recognises them.
/// </summary>
internal static class VhdlLibraryPreparer
{
    /// <summary><c>use library.package…</c> — captures library (1) and package (2).</summary>
    private static readonly Regex UseClauseRe = new(
        @"(?im)(?<=^|;)\s*use\s+([a-z_][a-z0-9_]*)\s*\.\s*([a-z_][a-z0-9_]*)",
        RegexOptions.Compiled, RegexLimits.Timeout);

    /// <summary><c>library X;</c> / <c>library X, Y;</c> — captures the name list (1).</summary>
    private static readonly Regex LibraryDeclRe = new(
        @"(?im)(?<=^|;)\s*library\s+([a-z_][a-z0-9_]*(?:\s*,\s*[a-z_][a-z0-9_]*)*)\s*;",
        RegexOptions.Compiled, RegexLimits.Timeout);

    /// <summary>
    /// The <c>use L.…</c> clauses of <paramref name="source"/> whose library has no
    /// <c>library L;</c> in the file (<c>std</c> and <c>work</c> are implicit): GHDL rejects
    /// them («no declaration for "l"»); Kmila declares the library implicitly (rule 26).
    /// Returns the library and the 1-based line of its first such <c>use</c>.
    /// </summary>
    public static IEnumerable<(string Library, int Line)> MissingLibraryClauses(string source)
    {
        string code = VhdlText.StripLineComments(source);
        var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "STD", "WORK" };
        foreach (Match m in LibraryDeclRe.Matches(code))
            foreach (var raw in m.Groups[1].Value.Split(','))
                declared.Add(raw.Trim());
        foreach (Match m in UseClauseRe.Matches(code))
            if (declared.Add(m.Groups[1].Value))
                yield return (m.Groups[1].Value, Position(code, m.Groups[1].Index).Line);
    }

    // VHDL's rule for names (G45): library and unit names compare without case.
    private static Interpreter.Ir.IrNames Names => HdlLanguages.Vhdl.Names;

    // The units of the ieee library as GHDL 6.0.0 has them (one list, shared with the IR lowering).
    private static IReadOnlySet<string> IeeeUnits => Interpreter.Vhdl.Analysis.StandardLibraries.IeeeUnits;

    /// <summary>
    /// The <c>use</c> clauses of <paramref name="source"/> whose unit is not in its library: an <c>ieee</c> unit GHDL does not
    /// have (<see cref="IeeeUnits"/>), or a <c>work</c> unit none of <paramref name="workUnits"/> is (M18: the units the load's
    /// sources declare; null when the project is unknown, so <c>work</c> is not checked). GHDL rejects them; a run goes on
    /// without the unit (rule 26), <c>kmila check</c> gives the error. Returns the unit as written, its 1-based line and
    /// column, and why (<see cref="UnknownUnit"/>).
    /// </summary>
    public static IEnumerable<(string Unit, int Line, int Column, string Reason)> UnknownUnits(string source, IReadOnlySet<string>? workUnits)
    {
        string code = VhdlText.BlankLineComments(source);
        foreach (Match m in UseClauseRe.Matches(code))
        {
            string library = m.Groups[1].Value, unit = m.Groups[2].Value;
            IReadOnlySet<string>? units =
                Names.Same(library, "IEEE") ? IeeeUnits
                : Names.Same(library, "WORK") && !Names.Same(unit, "ALL") ? workUnits
                : null;   // another library: PrepareAsync resolves it, or the load stops at its clause
            if (units is null || units.Contains(unit)) continue;
            var (line, column) = Position(code, m.Groups[2].Index);
            yield return (unit, line, column, UnknownUnit(library, unit, units));
        }
    }

    /// <summary>
    /// Why <c>use <paramref name="library"/>.<paramref name="unit"/></c> finds nothing, worded as GHDL's, and what to do:
    /// the nearest unit of the library when the name looks misspelled, else for <c>work</c> the file that declares it.
    /// </summary>
    private static string UnknownUnit(string library, string unit, IReadOnlySet<string> units) =>
        $"unit \"{unit.ToLowerInvariant()}\" not found in library \"{library.ToLowerInvariant()}\"" +
        (Constants.Closest(unit, units, maxDistance: 3) is { } near ? $"; did you mean `use {library}.{near}`?"
         : Names.Same(library, "WORK")
             ? "; add the file that declares it to the project, or check the spelling of the `use` clause"
             : "; check the spelling of the `use` clause");

    /// <summary>
    /// Compiles every library the sources import. Returns null when no library
    /// needs compiling (or no compiler is available).
    /// </summary>
    /// <exception cref="ParserException">
    /// A <c>use</c> clause names a library or an IEEE package the resolver doesn't know (UI queue M1): the error is at
    /// that clause (its file, line and column), as GHDL's. The build halts deliberately: we can't guess what the
    /// missing library would have contributed.
    /// </exception>
    public static async Task<IReadOnlyList<CompiledLibrary>?> PrepareAsync(
        LibraryCompiler.Services.LibraryCompiler compiler, IEnumerable<string> sources, CancellationToken ct)
    {
        // Each library entry the sources ask for, with the first `use` clause that asks for it (where its error goes).
        var requested = new Dictionary<string, UseClause>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in sources)
        {
            string source;
            try { source = File.ReadAllText(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // An unreadable sibling: its libraries are not prepared here; reading it to parse it reports the same failure.
                System.Diagnostics.Trace.TraceWarning($"[libraries] {path} could not be read ({e.Message}); its library clauses are not prepared");
                continue;
            }

            // Comments blanked, not removed: the offsets stay those of the file, so a clause's column is its own.
            string code = VhdlText.BlankLineComments(source);
            foreach (Match m in UseClauseRe.Matches(code))
            {
                var lib = m.Groups[1].Value;
                // STD is intrinsic; WORK is the project itself (parsed directly).
                if (string.Equals(lib, "STD", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(lib, "WORK", StringComparison.OrdinalIgnoreCase)) continue;

                // IEEE resolver entries are keyed by package (std_logic_1164, numeric_std, …); a user plugin's file
                // stem is both its library and its package entry.
                bool ieee = string.Equals(lib, "IEEE", StringComparison.OrdinalIgnoreCase);
                var entry = ieee ? m.Groups[2] : m.Groups[1];
                requested.TryAdd(entry.Value, new UseClause(path, lib, m.Groups[2].Value, ieee, Position(code, entry.Index)));
            }
        }

        // A `use L.…` without `library L;` runs as if the clause were there (rule 26); each
        // file's analysis reports it at the `use` line (MissingLibraryClauses).
        if (requested.Count == 0) return null;

        var unknown = requested
            .Where(r => compiler.Resolver.Resolve(r.Key) is null)
            .OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase)
            .Select(r => r.Value)
            .FirstOrDefault();
        if (unknown is { } use) throw use.NotFound();

        return await compiler
            .CompileAsync(requested.Keys, BuildExecutionMode.Linear, ct)
            .ConfigureAwait(false);
    }

    /// <summary>The 1-based line and column of <paramref name="offset"/> in <paramref name="code"/>.</summary>
    private static (int Line, int Column) Position(string code, int offset)
    {
        int lineStart = code.LastIndexOf('\n', Math.Max(0, offset - 1)) + 1;
        return (1 + code.AsSpan(0, offset).Count('\n'), offset - lineStart + 1);
    }

    /// <summary>A <c>use <paramref name="Library"/>.<paramref name="Package"/>…</c> clause of <paramref name="File"/>, at the name the resolver looks up.</summary>
    private sealed record UseClause(string File, string Library, string Package, bool Ieee, (int Line, int Column) At)
    {
        /// <summary>The error of a clause whose library (or IEEE package) the resolver does not know, worded as GHDL's.</summary>
        public ParserException NotFound() => ParserException.InFile(Ieee
            ? IeeeUnits.Contains(Package)
                ? $"Kmila has no copy of the IEEE package \"{Package.ToLowerInvariant()}\" to compile; " +
                  $"import it under Settings → Libraries, or remove the `use {Library}.{Package}` clause"
                : UnknownUnit(Library, Package, IeeeUnits)
            : $"cannot find resource library \"{Library.ToLowerInvariant()}\"; " +
              $"import it under Settings → Libraries before building, or remove the `use {Library}.…` clause",
            File, At.Line, At.Column);
    }

    /// <summary>
    /// Seeds the symbols of <paramref name="compiled"/> into the registries of the load <paramref name="load"/> (v3.2.7
    /// C1/C3: its own, so another project's library names never leak into this one): subprogram names into its
    /// <see cref="FunctionRegistry"/>, type names into its parser's <see cref="Parser.Services.UserTypeRegistry"/>
    /// (the «did you mean» hints).
    /// </summary>
    public static void Seed(DesignContext load, IEnumerable<CompiledLibrary> compiled)
    {
        foreach (var lib in compiled)
        foreach (var sym in lib.Functions)
        {
            switch (sym.Kind)
            {
                case LibrarySymbolKind.Function:
                case LibrarySymbolKind.Procedure:
                    load.Functions.Register(new FunctionDefinition
                    {
                        Name        = sym.Name,
                        PackageName = lib.LibraryName,
                        IsFunction      = sym.Kind == LibrarySymbolKind.Function
                    });
                    break;
                case LibrarySymbolKind.Type:
                    load.Parser.Types.Register(sym.Name);
                    break;
            }
        }
    }
}
