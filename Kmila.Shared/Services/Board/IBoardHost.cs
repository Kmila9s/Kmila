using Interpreter.Ir;

namespace Kmila.Shared.Services.Board;

/// <summary>
/// The board in the App (UI2-G2, P21): the board catalog, pin maps with their blocks, and the FPGA on a connected board
/// (load a .kbit, run, stop, status, watch). Optional: only desktop hosts that can open a serial port or a socket register
/// it (Kmila.Web through Kmila.Board, over KmilaHardware's <c>Kmila.Hardware</c>); Wasm, iOS and Android resolve null and
/// the «Placa» tab and Ajustes › Placas stay hidden. The tab, the /mcp agent tools and kmila-mcp share this one contract,
/// which returns data, never console text.
/// </summary>
/// <remarks>Every failure is a <see cref="BoardHostException"/> whose message says what happened, where and what to do.</remarks>
public interface IBoardHost
{
    /// <summary>The boards Kmila knows (KmilaHardware's catalog), by id.</summary>
    IReadOnlyList<BoardInfo> Boards();

    /// <summary>
    /// Every reason the pin map at <paramref name="mapPath"/> cannot drive its board with <paramref name="design"/>, one
    /// line each, as <c>kmila-board fpga build</c> words them. An unreadable map is one problem, not an exception.
    /// </summary>
    MapCheck CheckMap(string mapPath, BoardDesign design);

    /// <summary>The serial ports and the boards on the network (mDNS) that a connection could use.</summary>
    Task<IReadOnlyList<BoardAddressInfo>> FindAsync(CancellationToken ct = default);

    /// <summary>The open connection, or null.</summary>
    BoardConnection? Connection { get; }

    /// <summary>Raised when the connection opens, closes or the FPGA's state changes, for the tab and the agent band.</summary>
    event Action? Changed;

    /// <summary>Connects to <paramref name="address"/> (a serial port, <c>tcp:host</c>, an IP or a <c>kmila-*</c> name), closing any other.</summary>
    Task<BoardConnection> ConnectAsync(string address, CancellationToken ct = default);

    /// <summary>Closes the connection; the design keeps running on the board if it was running.</summary>
    Task DisconnectAsync();

    /// <summary>Sends <paramref name="kbit"/> (named <paramref name="name"/> in messages) to the board, which keeps it.</summary>
    Task<BoardLoadResult> LoadAsync(byte[] kbit, string name, IProgress<int>? progress = null, CancellationToken ct = default);

    /// <summary>Runs the .kbit the board keeps, which must be <see cref="BoardRunRequest.Kbit"/> (its clock port is found there).</summary>
    Task RunAsync(BoardRunRequest run, CancellationToken ct = default);

    /// <summary>Stops the FPGA; its pins go back to input and its .kbit stays.</summary>
    Task StopAsync(CancellationToken ct = default);

    /// <summary>The FPGA's state; with <paramref name="kbit"/>, also whether the board keeps that very .kbit.</summary>
    Task<BoardFpgaStatus> StatusAsync(byte[]? kbit = null, CancellationToken ct = default);

    /// <summary>The signals of <paramref name="kbit"/> a watch can read: its ports, its watches and the pads of its pins.</summary>
    IReadOnlyList<string> WatchableSignals(byte[] kbit, string name);

    /// <summary>The values of <paramref name="signals"/> (all outputs when null) at one instant between two cycles.</summary>
    Task<BoardWatchSample> WatchAsync(byte[] kbit, string name, IReadOnlyList<string>? signals, CancellationToken ct = default);

    /// <summary>The board's blocks library, to add to a project: the VHDL package and its simulation models.</summary>
    IReadOnlyList<BoardLibraryFile> Library();

    /// <summary>
    /// The same library as sources the engine analyses on its own (M16, P26): when a design names one of their units
    /// (<c>use work.kmila_hw.all</c>, a block's entity) and the project declares none, the load reads them from here, so a
    /// board design simulates without copying them; a project that copied them keeps its own. Each one's origin names the
    /// KmilaHardware version they come from, so a message about them says where it is.
    /// </summary>
    IReadOnlyList<Kmila.Frontend.ImplicitSource> ImplicitSources();

    /// <summary>The board's block types (<c>kmila_uart</c>, <c>kmila_pwm</c>…) and the pins each takes in a map.</summary>
    IReadOnlyList<BoardBlockType> BlockTypes();
}

/// <summary>A block type of the board: its component name, what it does and the board pins a map gives it.</summary>
public sealed record BoardBlockType(string Type, string Summary, IReadOnlyList<BoardBlockPin> Pins);

/// <summary>A pin a block takes in the map (<c>"blocks": {"u_uart": {"tx": "GPIO4"}}</c>): its role and whether it drives the pin.</summary>
public sealed record BoardBlockPin(string Role, bool Output);

/// <summary>A board of the catalog.</summary>
public sealed record BoardInfo(string Id, string Name, string Mcu, double Voltage, bool Verified, IReadOnlyList<BoardPinInfo> Pins);

/// <summary>A pin of a board: its name, GPIO number, what it can do and why it is reserved, if it is.</summary>
public sealed record BoardPinInfo(string Name, int Number, IReadOnlyList<string> Capabilities, string? Reserved, string? Note);

/// <summary>The design a map is checked against: the top's ports and its instances (the board's blocks among them).</summary>
public sealed record BoardDesign(string Top, IReadOnlyList<BoardDesignPort> Ports, IReadOnlyList<BoardDesignInstance> Instances)
{
    /// <summary>
    /// The top <paramref name="design"/> as the map sees it: its ports with their declared bits and its instances. Give the
    /// unit as written, not a flattened one: flattening dissolves the instances, the blocks among them.
    /// </summary>
    public static BoardDesign Of(string top, IrDesign design) => new(
        top,
        [.. design.Ports.Where(p => p.PortMode is not null).Select(p => new BoardDesignPort(
            p.Name,
            IsInput: p.PortMode is IrPortMode.In or IrPortMode.InOut,
            IsOutput: p.PortMode is IrPortMode.Out or IrPortMode.InOut or IrPortMode.Buffer,
            p.Width,
            Low: p.Range is { } r ? Math.Min(r.Left, r.Right) : 0,
            High: p.Range is { } r2 ? Math.Max(r2.Left, r2.Right) : p.Width - 1))],
        [.. design.Instances.Select(i => new BoardDesignInstance(i.Label, i.Unit))]);
}

/// <summary>A port of the design: direction, width and its declared bit range.</summary>
public sealed record BoardDesignPort(string Name, bool IsInput, bool IsOutput, int Width, int Low, int High);

/// <summary>An instance of the design: its label and the unit it instantiates (a block when that is a <c>kmila_*</c> type).</summary>
public sealed record BoardDesignInstance(string Label, string Unit);

/// <summary>A map's check: its board (null when the map could not be read) and its problems (empty: usable).</summary>
public sealed record MapCheck(string MapPath, string? Board, IReadOnlyList<string> Problems)
{
    /// <summary>True when the map can drive its board with the design.</summary>
    public bool Ok => Problems.Count == 0;
}

/// <summary>Where a board can be reached: a serial port or a board on the network.</summary>
public sealed record BoardAddressInfo(string Address, BoardAddressKind Kind, string? Detail);

/// <summary>How a board is reached.</summary>
public enum BoardAddressKind { Serial, Network }

/// <summary>An open connection: where, which board, its firmware and whether that firmware runs the board's blocks.</summary>
public sealed record BoardConnection(string Where, string BoardId, string Firmware, string Variant, bool RunsBlocks);

/// <summary>A .kbit the board took: its size, CRC32 and how long it took.</summary>
public sealed record BoardLoadResult(int Bytes, string Crc32, TimeSpan Elapsed, string? Warning);

/// <summary>How the board clocks the design: its timer at <see cref="BoardRunRequest.Hz"/>, as fast as it can, or no clock.</summary>
public enum BoardRunMode { Timer, Fastest, Free }

/// <summary>The run modes as the agents' tools write them (timer, fastest, free): one reading for kmila-mcp and /mcp.</summary>
public static class BoardRunModes
{
    /// <summary>The modes, in words: «timer, fastest, free».</summary>
    public static string Names { get; } = string.Join(", ", Enum.GetNames<BoardRunMode>().Select(n => n.ToLowerInvariant()));

    /// <summary>The mode named <paramref name="text"/> (any case); null when it names none (a number is not a mode).</summary>
    public static BoardRunMode? Parse(string text) =>
        Enum.GetValues<BoardRunMode>().Select(m => (BoardRunMode?)m)
            .FirstOrDefault(m => string.Equals(m.ToString(), text.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// A run of the .kbit the board keeps (<see cref="Kbit"/>, to find <see cref="Clock"/>'s port: by that name, else the
/// input named like a clock). <see cref="Cycles"/> 0 runs until stopped.
/// </summary>
public sealed record BoardRunRequest(byte[] Kbit, string Name, BoardRunMode Mode, double? Hz = null, string? Clock = null, uint Cycles = 0);

/// <summary>The FPGA's state on the board.</summary>
public enum BoardFpgaState { Empty, Stopped, Running }

/// <summary>
/// The FPGA's status: its state, the .kbit it keeps (and whether it is the one asked about), the run, autorun, memory, and
/// its last problem in words (problems 15–18 are the board's blocks).
/// </summary>
public sealed record BoardFpgaStatus(
    BoardFpgaState State,
    long Size,
    string Crc32,
    bool? IsThisKbit,
    string? Run,
    ulong Cycles,
    string Autorun,
    long HeapFree,
    long FlashSpace,
    string? Problem);

/// <summary>One reading of watched signals: the cycle and each signal's value as bits.</summary>
public sealed record BoardWatchSample(ulong Cycle, IReadOnlyList<BoardWatchValue> Values);

/// <summary>A watched signal's value.</summary>
public sealed record BoardWatchValue(string Signal, string Bits);

/// <summary>A file of the board's blocks library: its file name and text.</summary>
public sealed record BoardLibraryFile(string FileName, string Text, string Purpose);

/// <summary>A board operation that failed: the message says what, where and what to do (rule 25).</summary>
public sealed class BoardHostException(string message, Exception? inner = null) : Exception(message, inner);
