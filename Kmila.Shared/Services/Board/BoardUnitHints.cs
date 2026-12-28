using Kmila.Frontend;
using Kmila.Shared.Services.Api;

namespace Kmila.Shared.Services.Board;

/// <summary>
/// The one source of the App's advice about the board's units (M18, P26): what a load hands the engine as
/// <c>UnitHints</c>, so that a design naming <c>kmila_hw</c> in a head without the board (every published head: their
/// builds carry no KmilaHardware) says how to get it instead of only «unit not found». With a board there is nothing to
/// advise: its library goes with every load as implicit sources (<see cref="IBoardHost.ImplicitSources"/>).
/// </summary>
/// <remarks>
/// Only <c>kmila_hw</c> for now: the block entities (<c>kmila_uart</c>, <c>kmila_pwm</c>…) are named in KmilaHardware's
/// <c>HardBlocks</c>, which a head without the board does not have (in «Pendientes», 2026-12-25). Their use in a design
/// goes through <c>use work.kmila_hw.all</c>, whose error is the first one and carries this advice.
/// </remarks>
public static class BoardUnitHints
{
    /// <summary>The board's package, as its library declares it.</summary>
    public const string Package = "kmila_hw";

    /// <summary>
    /// In English like the engine's messages it completes. The button is Board › «Copy the blocks into the project»
    /// (BOARD_LIBRARY_ADD); the other two are the agents' and the terminal's ways.
    /// </summary>
    public const string MissingPackageAdvice =
        "kmila_hw is the board's blocks library, and this Kmila has no board to bring it: copy kmila_hw.vhd and " +
        "kmila_hw_models.vhd into the project, from Board › Copy the blocks into the project in a Kmila with the board, " +
        "the kmila_fpga_library tool of kmila-mcp, or kmila-board fpga library --out DIR";

    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();
    private static readonly IReadOnlyDictionary<string, string> WithoutBoard =
        new Dictionary<string, string> { [Package] = MissingPackageAdvice };

    /// <summary>The advice for a load in a host with <paramref name="board"/> (null: the host has none).</summary>
    public static IReadOnlyDictionary<string, string> For(IBoardHost? board) => board is null ? WithoutBoard : None;

    /// <summary>
    /// <paramref name="request"/> with what this host knows about the board's units: its blocks library as implicit sources
    /// (P26) or, where there is no board, how to get it (M18). Every load of the App asks through here, so none takes one and
    /// forgets the other.
    /// </summary>
    public static DesignRequest WithBoard(this DesignRequest request, IBoardHost? board) =>
        request with { ImplicitSources = board?.ImplicitSources() ?? [], UnitHints = For(board) };

    /// <summary>The same for a headless run, whose load takes both from its options.</summary>
    public static HeadlessRunOptions WithBoard(this HeadlessRunOptions options, IBoardHost? board) =>
        options with { ImplicitSources = board?.ImplicitSources() ?? [], UnitHints = For(board) };
}
