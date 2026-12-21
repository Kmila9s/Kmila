namespace Kmila.Frontend;

/// <summary>
/// The VHDL libraries (v3.3.1 A3): resolves the <c>library</c>/<c>use</c> clauses through the host's
/// <see cref="LibraryCompiler.Services.LibraryCompiler"/> (built by <c>LibraryCompilerFactory.Create</c>, with its disk cache).
/// </summary>
public sealed class VhdlLibraryService(LibraryCompiler.Services.LibraryCompiler compiler) : IHdlLibraryService
{
    /// <inheritdoc />
    public HdlLanguage Language => HdlLanguages.Vhdl;

    /// <inheritdoc />
    public async Task<PreparedLibraries?> PrepareAsync(IReadOnlyList<string> sources, CancellationToken cancellationToken = default) =>
        PreparedLibraries.Of(await VhdlLibraryPreparer.PrepareAsync(compiler, sources, cancellationToken).ConfigureAwait(false));
}
