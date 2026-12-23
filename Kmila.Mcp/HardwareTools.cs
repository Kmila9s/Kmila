#if KMILA_HAS_HARDWARE
using System.ComponentModel;
using Kmila.CLI.Simulation;
using Kmila.Shared.Services.Board;
using ModelContextProtocol.Server;

namespace Kmila.Mcp;

/// <summary>
/// The board's tools (UI2-G2, P21), as <c>kmila-board</c>'s, over the same <see cref="IBoardHost"/> the App's «Placa»
/// view uses: the catalog, pin maps checked against a design, the blocks library, and the FPGA of a connected board
/// (one connection for the server; load, run, stop, status, watch). Building a .kbit comes with HW6 (Kmila's synthesizer).
/// </summary>
[McpServerToolType]
public sealed class HardwareTools
{
    // One board connection for the whole server, as a board takes one session at a time.
    private static readonly IBoardHost Board = new Kmila.Board.BoardService();

    [McpServerTool(Name = "kmila_board_list", ReadOnly = true, Idempotent = true)]
    [Description("Lists the boards Kmila knows (its catalog): id, name, microcontroller, voltage, whether it was verified on a real board, and its pins (name, GPIO number, capabilities, why reserved).")]
    public static Task<IReadOnlyList<BoardInfo>> List(CancellationToken cancellationToken = default) =>
        ToolGate.Run(() => Board.Boards(), cancellationToken);

    [McpServerTool(Name = "kmila_pinmap_check", ReadOnly = true, Idempotent = true)]
    [Description("Checks a pin map (*.json with board, bindings, clock, blocks) against a design, as `kmila-board fpga build --map` does: every reason the map cannot drive its board with the design's ports and its board blocks (kmila_uart, kmila_pwm…), one per line. Ok when there are none.")]
    public static Task<MapCheck> CheckMap(
        [Description("The pin map file.")] string map,
        [Description("The design's top file (its entity's ports and its kmila_* instances are checked).")] string top,
        [Description("Other HDL files the top needs (packages, entities; the board's kmila_hw.vhd).")] string[]? extras = null,
        [Description("The entity to check; default: the top file's.")] string? entity = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.Run(() =>
        {
            var files = ToolErrors.ExistingFiles([map, top, .. extras ?? []]);
            // The unit as written: flattening would dissolve the instances, the blocks among them.
            using var loaded = DesignLoader.Load(files[1], [.. files.Skip(2)], entity, elaborate: false);
            return Board.CheckMap(files[0], BoardDesign.Of(loaded.Top.Name, loaded.Top.Design));
        }, cancellationToken);

    [McpServerTool(Name = "kmila_fpga_library", Destructive = false)]
    [Description("Writes the board's blocks library into a folder: kmila_hw.vhd (the blocks as VHDL components: use work.kmila_hw.all) and kmila_hw_models.vhd (their simulation models). Add both to a design that instantiates kmila_uart, kmila_pwm, kmila_udp, kmila_espnow or kmila_ble to simulate it. Existing files with those names are overwritten.")]
    public static Task<IReadOnlyList<string>> Library(
        [Description("The folder to write into (created when missing).")] string folder,
        CancellationToken cancellationToken = default) =>
        ToolGate.Run<IReadOnlyList<string>>(() =>
        {
            string dir = Path.GetFullPath(folder);
            Directory.CreateDirectory(dir);
            return [.. Board.Library().Select(f =>
            {
                string path = Path.Combine(dir, f.FileName);
                File.WriteAllText(path, f.Text);
                return path;
            })];
        }, cancellationToken);

    [McpServerTool(Name = "kmila_board_find", ReadOnly = true)]
    [Description("Finds where a board can be reached: the serial ports and the boards announced on the network (mDNS, about 2 s).")]
    public static Task<IReadOnlyList<BoardAddressInfo>> Find(CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(() => Board.FindAsync(cancellationToken), cancellationToken);

    [McpServerTool(Name = "kmila_board_connect")]
    [Description("Connects to a board (closing any other connection): a serial port (/dev/ttyUSB0, COM3), tcp:host, an IP, or a board name (kmila-945b14). Over Wi-Fi the board must have been paired (kmila-board pair); its key comes from the system's secret store. Returns the board, its firmware and whether that firmware runs the board's blocks (0.6.0 or later).")]
    public static Task<BoardConnection> Connect(
        [Description("Where the board is (kmila_board_find lists the places).")] string address,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(() => Board.ConnectAsync(address, cancellationToken), cancellationToken);

    [McpServerTool(Name = "kmila_board_disconnect", Idempotent = true)]
    [Description("Closes the board connection. A design running on the board keeps running.")]
    public static Task<string> Disconnect(CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(async () =>
        {
            await Board.DisconnectAsync();
            return "disconnected";
        }, cancellationToken);

    [McpServerTool(Name = "kmila_fpga_load")]
    [Description("Loads a .kbit into the connected board, which keeps it (it survives a power cycle). A .kbit with board blocks needs firmware 0.6.0 or later; the error says how to flash it.")]
    public static Task<BoardLoadResult> Load(
        [Description("The .kbit file.")] string kbit,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(() => Board.LoadAsync(Read(kbit), kbit, null, cancellationToken), cancellationToken);

    [McpServerTool(Name = "kmila_fpga_run")]
    [Description("Runs the .kbit the board keeps (it must be the given one: its clock port is found there). Modes: timer (the board's timer clocks the design at hz), fastest (one cycle after another), free (no clock: only inputs). It keeps running without the PC until kmila_fpga_stop.")]
    public static Task<BoardFpgaStatus> Run(
        [Description("The .kbit the board keeps.")] string kbit,
        [Description("timer, fastest or free.")] string mode = "timer",
        [Description("For timer: the clock's frequency in Hz (0.5, 2, 1000…).")] double? hz = null,
        [Description("The input that clocks the design; default: the one-bit input named like a clock (clk, clock…).")] string? clock = null,
        [Description("Cycles to run, then stop; 0: until stopped.")] uint cycles = 0,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(async () =>
        {
            var image = Read(kbit);
            var runMode = mode.Trim() switch
            {
                "timer" => BoardRunMode.Timer,
                "fastest" => BoardRunMode.Fastest,
                "free" => BoardRunMode.Free,
                _ => throw ToolErrors.Usage($"mode '{mode}' is not one of timer, fastest, free"),
            };
            await Board.RunAsync(new BoardRunRequest(image, kbit, runMode, hz, clock, cycles), cancellationToken);
            return await Board.StatusAsync(image, cancellationToken);
        }, cancellationToken);

    [McpServerTool(Name = "kmila_fpga_stop", Idempotent = true)]
    [Description("Stops the board's FPGA: its pins go back to input; the .kbit stays.")]
    public static Task<BoardFpgaStatus> Stop(CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(async () =>
        {
            await Board.StopAsync(cancellationToken);
            return await Board.StatusAsync(null, cancellationToken);
        }, cancellationToken);

    [McpServerTool(Name = "kmila_fpga_status", ReadOnly = true)]
    [Description("The board's FPGA: empty, stopped or running; the .kbit it keeps (and whether it is the given one), the run, cycles, autorun, memory, and its last problem in words (problems 15–18 are the board's blocks).")]
    public static Task<BoardFpgaStatus> Status(
        [Description("Optional: a .kbit to compare with the one the board keeps.")] string? kbit = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(() => Board.StatusAsync(kbit is null ? null : Read(kbit), cancellationToken), cancellationToken);

    [McpServerTool(Name = "kmila_fpga_watch", ReadOnly = true)]
    [Description("Reads signals of the design running on the board at one instant between two cycles: its ports, its watches and the pads of its pins (GPIOn). Default: every output. The .kbit must be the one the board keeps (the signals' numbers come from it).")]
    public static Task<BoardWatchSample> Watch(
        [Description("The .kbit the board keeps.")] string kbit,
        [Description("The signals to read, by name; default: every output.")] string[]? signals = null,
        CancellationToken cancellationToken = default) =>
        ToolGate.RunAsync(() => Board.WatchAsync(Read(kbit), kbit, signals, cancellationToken), cancellationToken);

    private static byte[] Read(string kbit) => File.ReadAllBytes(ToolErrors.ExistingFiles([kbit])[0]);
}
#endif
