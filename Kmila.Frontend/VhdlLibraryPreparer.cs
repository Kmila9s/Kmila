using System.Text.RegularExpressions;
using Interpreter.Models;
using Interpreter.Services;
using LibraryCompiler.Repositories;
using LibraryCompiler.Services;
using Parser.Models;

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
        @"(?im)^\s*use\s+([a-z_][a-z0-9_]*)\s*\.\s*([a-z_][a-z0-9_]*)",
        RegexOptions.Compiled);

    /// <summary><c>library X;</c> / <c>library X, Y;</c> — captures the name list (1).</summary>
    private static readonly Regex LibraryDeclRe = new(
        @"(?im)^\s*library\s+([a-z_][a-z0-9_]*(?:\s*,\s*[a-z_][a-z0-9_]*)*)\s*;",
        RegexOptions.Compiled);

    /// <summary>
    /// Compiles every library the sources import. Returns null when no library
    /// needs compiling (or no compiler is available).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A <c>use</c> clause lacks its <c>library</c> declaration, or names a
    /// library the resolver doesn't know. The build halts deliberately: we
    /// can't guess what the missing library would have contributed.
    /// </exception>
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
                yield return (m.Groups[1].Value, 1 + code.AsSpan(0, m.Groups[1].Index).Count('\n'));
    }

    public static async Task<IReadOnlyList<CompiledLibrary>?> PrepareAsync(
        LibraryCompiler.Services.LibraryCompiler? compiler, IEnumerable<string> sources, CancellationToken ct)
    {
        if (compiler is null) return null;

        var requestedPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // STD / WORK / IEEE are implicit in VHDL, no declaration needed.
        var declaredViaLibraryClause = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "STD", "WORK", "IEEE" };
        var useClauseLibraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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

            source = VhdlText.StripLineComments(source);

            foreach (Match m in LibraryDeclRe.Matches(source))
                foreach (var raw in m.Groups[1].Value.Split(','))
                {
                    var name = raw.Trim();
                    if (name.Length > 0) declaredViaLibraryClause.Add(name);
                }

            foreach (Match m in UseClauseRe.Matches(source))
            {
                var lib = m.Groups[1].Value;
                var pkg = m.Groups[2].Value;
                useClauseLibraries.Add(lib);

                // STD is intrinsic; WORK is the project itself (parsed directly).
                if (string.Equals(lib, "STD", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(lib, "WORK", StringComparison.OrdinalIgnoreCase)) continue;

                // IEEE resolver entries are keyed by package (std_logic_1164,
                // numeric_std, …); a user plugin's file stem is both its
                // library and its package entry.
                requestedPackages.Add(string.Equals(lib, "IEEE", StringComparison.OrdinalIgnoreCase) ? pkg : lib);
            }
        }

        // A `use L.…` without `library L;` runs as if the clause were there (rule 26); each
        // file's analysis reports it at the `use` line (MissingLibraryClauses).
        if (requestedPackages.Count == 0) return null;

        var unknown = requestedPackages
            .Where(name => compiler.Resolver.Resolve(name) is null)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (unknown.Count > 0)
        {
            var first = unknown[0];
            throw new InvalidOperationException(
                $"Library '{first}' not found. Import it under " +
                "Settings → Libraries before building, or remove the " +
                $"corresponding `use {first}.…` clause.");
        }

        return await compiler
            .CompileAsync(requestedPackages, BuildExecutionMode.Linear, ct)
            .ConfigureAwait(false);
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
