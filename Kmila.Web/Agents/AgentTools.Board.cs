using System.ComponentModel;
using Kmila.Shared.Services.Agents;
using Kmila.Shared.Services.Board;
using ModelContextProtocol.Server;

namespace Kmila.Web.Agents;

/// <summary>
/// UI2-G2 (P21): the board's tools on the open Kmila, over the same <see cref="IBoardHost"/> as the editor's «Placa»
/// view, so an agent and the user see one connection and one FPGA. Paths are relative to the project's folder.
/// </summary>
public sealed partial class AgentTools
{
    private IBoardHost Board => services.GetService(typeof(IBoardHost)) as IBoardHost
        ?? throw new AgentToolException("this Kmila cannot reach a board: board support comes with the desktop version (Kmila.Web built with KmilaHardware)");

    [McpServerTool(Name = "kmila_board_status", ReadOnly = true)]
    [Description("The board Kmila is connected to (the editor's Board view shares it): where, which board, its firmware; and its FPGA's status (empty, stopped, running; the .kbit it keeps, the run, its last problem in words). Not connected: says so.")]
    public Task<string> BoardStatus() =>
        Call("kmila_board_status", "read the board's status", async () =>
        {
            if (Board.Connection is not { } c) return "no board is connected; the user connects one in the editor's Board view, or use kmila_board_connect";
            var s = await Board.StatusAsync();
            return $"connected to {c.BoardId} on {c.Where}, firmware {c.Firmware} ({c.Variant}){(c.RunsBlocks ? "" : "; this firmware does not run the board's blocks")}; " +
                   $"FPGA {s.State}" + (s.State == BoardFpgaState.Empty ? "" : $", .kbit {s.Size} bytes CRC32 {s.Crc32}, run: {s.Run ?? "not yet"}, {s.Cycles} cycles") +
                   (s.Problem is null ? "" : $"; last problem: {s.Problem}");
        });

    [McpServerTool(Name = "kmila_board_connect")]
    [Description("Connects Kmila to a board (the editor's Board view shows it): a serial port (/dev/ttyUSB0, COM3), tcp:host, an IP or a board name (kmila-945b14).")]
    public Task<BoardConnection> BoardConnect(
        [Description("Where the board is.")] string address) =>
        Call("kmila_board_connect", $"connected to the board at {address}", () => Board.ConnectAsync(address));

    [McpServerTool(Name = "kmila_pinmap_check", ReadOnly = true)]
    [Description("Checks a project's pin map (*.json: board, bindings, clock, blocks) against one of its entities, as `kmila-board fpga build --map`: every reason the map cannot drive its board with the entity's ports and board blocks, one per line.")]
    public Task<MapCheck> PinMapCheck(
        [Description("The project's id.")] int projectId,
        [Description("The map's path relative to the project folder.")] string map,
        [Description("The entity whose ports and kmila_* instances are checked.")] string top) =>
        Call("kmila_pinmap_check", $"checked {map} against {top}", async () =>
            Board.CheckMap(await workspace.FileOnDiskAsync(projectId, map), await workspace.BoardDesignAsync(projectId, top)));

    [McpServerTool(Name = "kmila_fpga")]
    [Description("Acts on the connected board's FPGA with a project's .kbit: load (the board keeps it), run (mode timer at hz, fastest or free; clock: the input that clocks it), stop, or watch (signals by name; default every output). Returns the FPGA's status, or the watched values.")]
    public Task<string> Fpga(
        [Description("The project's id.")] int projectId,
        [Description("load, run, stop or watch.")] string action,
        [Description("The .kbit's path relative to the project folder (not needed for stop).")] string? kbit = null,
        [Description("For run: timer, fastest or free.")] string mode = "timer",
        [Description("For run with timer: the clock's frequency in Hz.")] double? hz = null,
        [Description("For run: the input that clocks the design; default: the one named like a clock.")] string? clock = null,
        [Description("For watch: the signals to read.")] string[]? signals = null) =>
        Call("kmila_fpga", $"{action} {kbit} on the board", async () =>
        {
            string verb = action.Trim();
            if (verb == "stop")
            {
                await Board.StopAsync();
                return Describe(await Board.StatusAsync());
            }
            if (string.IsNullOrWhiteSpace(kbit)) throw new AgentToolException($"{verb} needs kbit: the .kbit's path relative to the project folder");
            string full = await workspace.FileOnDiskAsync(projectId, kbit);
            byte[] image = await File.ReadAllBytesAsync(full);
            switch (verb)
            {
                case "load":
                    var loaded = await Board.LoadAsync(image, kbit);
                    return $"{loaded.Bytes} bytes stored on the board (CRC32 {loaded.Crc32}) in {loaded.Elapsed.TotalMilliseconds:0} ms" +
                           (loaded.Warning is null ? "" : $"; {loaded.Warning}");
                case "run":
                    var runMode = mode.Trim() switch
                    {
                        "timer" => BoardRunMode.Timer,
                        "fastest" => BoardRunMode.Fastest,
                        "free" => BoardRunMode.Free,
                        _ => throw new AgentToolException($"mode '{mode}' is not one of timer, fastest, free"),
                    };
                    await Board.RunAsync(new BoardRunRequest(image, kbit, runMode, hz, clock));
                    return Describe(await Board.StatusAsync(image));
                case "watch":
                    var w = await Board.WatchAsync(image, kbit, signals);
                    return $"cycle {w.Cycle}: " + string.Join(", ", w.Values.Select(v => $"{v.Signal}={v.Bits}"));
                default:
                    throw new AgentToolException($"unknown action '{action}'; use load, run, stop or watch");
            }
        });

    private static string Describe(BoardFpgaStatus s) =>
        $"FPGA {s.State}" + (s.State == BoardFpgaState.Empty ? "" : $", run: {s.Run ?? "not yet"}, {s.Cycles} cycles") +
        (s.Problem is null ? "" : $"; last problem: {s.Problem}");
}
