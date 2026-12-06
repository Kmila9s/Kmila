namespace Kmila.Shared.Services;

/// <summary>What a person imports into Kmila from Settings.</summary>
public enum UserAssetKind
{
    /// <summary>An FPGA device description: a JSON object with a <c>model</c>.</summary>
    Fpga,
    /// <summary>A language dictionary: a JSON object of <c>"KEY": "text"</c> pairs.</summary>
    Language,
    /// <summary>A VHDL library: a .vhd/.vhdl file that declares at least one unit.</summary>
    Library,
}

/// <summary>Why <see cref="UserAssetStore.ImportAsync"/> saved nothing.</summary>
public enum AssetImportFailure
{
    /// <summary>The file was saved.</summary>
    None,
    /// <summary>The picked file has no name to save it under.</summary>
    NoFileName,
    /// <summary>The file is not JSON; <see cref="AssetImportResult.Line"/> and <see cref="AssetImportResult.Position"/> say where it breaks.</summary>
    NotJson,
    /// <summary>A language file is JSON but not an object of key/text pairs.</summary>
    NotAnObject,
    /// <summary>An FPGA file is JSON but has no <c>model</c> naming the device.</summary>
    NoModel,
    /// <summary>A library file declares no entity, package, function or procedure.</summary>
    NoVhdlDeclaration,
    /// <summary>Reading or writing failed; the detail is the exception's message (the trace is in the log).</summary>
    Error,
}

/// <summary>Outcome of an import from Settings: where the file was saved, or why it was not (rule 25).</summary>
/// <param name="SavedPath">The saved file; null when the import failed.</param>
/// <param name="Failure">Why nothing was saved, or <see cref="AssetImportFailure.None"/>.</param>
/// <param name="Detail">The parser's or the exception's reason.</param>
/// <param name="Line">For <see cref="AssetImportFailure.NotJson"/>: the line where the JSON breaks, from 1.</param>
/// <param name="Position">For <see cref="AssetImportFailure.NotJson"/>: the position in that line, from 1.</param>
public sealed record AssetImportResult(string? SavedPath, AssetImportFailure Failure, string? Detail = null, long Line = 0, long Position = 0)
{
    internal static AssetImportResult Failed(AssetImportFailure failure, string? detail = null, long line = 0, long position = 0) =>
        new(null, failure, detail, line, position);

    /// <summary>
    /// The failure in the person's words: what is wrong with the file, where, and what to do.
    /// Empty when the file was saved.
    /// </summary>
    public string Describe(Traductor t) => Failure switch
    {
        AssetImportFailure.None => string.Empty,
        AssetImportFailure.NoFileName => t.T("ASSET_ERR_NO_FILE_NAME"),
        AssetImportFailure.NotJson => t.T("ASSET_ERR_NOT_JSON_FMT", Line, Position, Detail ?? string.Empty),
        AssetImportFailure.NotAnObject => t.T("ASSET_ERR_LANG_NOT_OBJECT"),
        AssetImportFailure.NoModel => t.T("ASSET_ERR_FPGA_NO_MODEL"),
        AssetImportFailure.NoVhdlDeclaration => t.T("ASSET_ERR_LIB_NO_DECLARATION"),
        _ => t.T("ASSET_ERR_FAILED_FMT", Detail ?? string.Empty),
    };
}
