using Kmila.Frontend;

namespace Kmila.Shared.Services;

/// <summary>Source code turned into a block-editor workspace: its JSON and how many statements stayed raw text blocks.</summary>
/// <param name="WorkspaceJson">The workspace, in the block editor's JSON.</param>
/// <param name="RawCount">Statements the codec could not turn into typed blocks (kept as raw text).</param>
public sealed record BlockWorkspace(string WorkspaceJson, int RawCount);

/// <summary>A block-editor workspace turned back into source code, and what the codec could not express.</summary>
/// <param name="Source">The emitted source.</param>
/// <param name="Diagnostics">One entry per block the codec emitted with a problem, each at its line of <paramref name="Source"/>.</param>
public sealed record BlockSource(string Source, IReadOnlyList<EmitterDiagnostic> Diagnostics)
{
    /// <summary>
    /// Which block wrote each line of <see cref="Source"/> (1-based line → block id; the first block on a line), so an editor
    /// can take a diagnostic or a caret line back to its block (engine queue M11). Empty when the workspace had no blocks.
    /// </summary>
    public IReadOnlyDictionary<int, string> BlockLineMap { get; init; } = new Dictionary<int, string>();
}

/// <summary>
/// The block editor's codec for one HDL language: source ↔ workspace JSON, and the toolbox it offers.
/// A new language adds its own implementation to <see cref="BlockCodecs"/>.
/// </summary>
public interface IBlockCodec
{
    /// <summary>Language this codec reads and writes.</summary>
    HdlLanguage Language { get; }

    /// <summary>The block editor's toolbox for this language (JSON).</summary>
    string ToolboxJson { get; }

    /// <summary>The workspace for <paramref name="source"/>.</summary>
    BlockWorkspace ToBlocks(string? source);

    /// <summary>The source for <paramref name="workspaceJson"/>.</summary>
    BlockSource ToSource(string? workspaceJson);
}

/// <summary>The block codec of each HDL language.</summary>
public static class BlockCodecs
{
    private static readonly IReadOnlyList<IBlockCodec> All = [new VhdlBlockCodec()];

    /// <summary>The codec for <paramref name="language"/>, or null when the language has no block editor.</summary>
    public static IBlockCodec? For(HdlLanguage language) => All.FirstOrDefault(c => c.Language == language);

    /// <summary>
    /// The codec for the file at <paramref name="path"/>: an HDL source whose language has one (UI2-E2). Null for any
    /// other file (a .kviz canvas, Markdown, JSON, a generated <c>_elaborated_</c> file): turning it into blocks
    /// would rewrite it as HDL.
    /// </summary>
    public static IBlockCodec? ForPath(string? path) =>
        !string.IsNullOrEmpty(path) && HdlLanguages.IsHdlSource(path) && HdlLanguages.FromPath(path) is { } language ? For(language) : null;
}

/// <summary>VHDL's block codec: <see cref="VhdlBlockBuilder"/> one way and <see cref="VhdlBlockEmitter"/> the other, a fresh one per call.</summary>
public sealed class VhdlBlockCodec : IBlockCodec
{
    /// <inheritdoc />
    public HdlLanguage Language => HdlLanguages.Vhdl;

    /// <inheritdoc />
    public string ToolboxJson => VhdlBlockEmitter.ToolboxJson;

    /// <inheritdoc />
    public BlockWorkspace ToBlocks(string? source)
    {
        var builder = new VhdlBlockBuilder();
        string json = builder.Build(source);
        return new BlockWorkspace(json, builder.LastRawCount);
    }

    /// <inheritdoc />
    public BlockSource ToSource(string? workspaceJson)
    {
        var emitter = new VhdlBlockEmitter();
        string source = emitter.Emit(workspaceJson);
        return new BlockSource(source, emitter.LastDiagnostics) { BlockLineMap = emitter.LastBlockLineMap };
    }
}
