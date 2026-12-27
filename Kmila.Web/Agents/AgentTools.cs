using System.ComponentModel;
using Kmila.Shared.Services.Agents;
using Kmila.Shared.Services.Ui;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Kmila.Web.Agents;

/// <summary>
/// UI2-F3: the tools an agent uses on the open Kmila (<c>/mcp</c>). Each call shows in the band «An agent is using
/// Kmila» (<see cref="AgentBridge"/>); a failure reaches the agent with what, where and why (rule 25).
/// </summary>
[McpServerToolType]
public sealed partial class AgentTools(AgentWorkspace workspace, AgentBridge bridge, IServiceProvider services, ILogger<AgentTools> logger)
{
    [McpServerTool(Name = "kmila_list_projects", ReadOnly = true)]
    [Description("Lists the user's Kmila projects: id, name, folder on disk, and whether it is open in Kmila's editor now.")]
    public Task<IReadOnlyList<AgentWorkspace.ProjectInfo>> ListProjects() =>
        Call("kmila_list_projects", "listed the projects", workspace.ListProjectsAsync);

    [McpServerTool(Name = "kmila_list_files", ReadOnly = true)]
    [Description("Lists a project's files with how each stands against Kmila: UpToDate, or a change outside Kmila that waits for the user (ChangedOutside, Conflict, DeletedOutside, NewOutside); byAgent marks the ones an agent wrote.")]
    public Task<IReadOnlyList<AgentWorkspace.FileInfo>> ListFiles(
        [Description("The project's id (kmila_list_projects).")] int projectId) =>
        Call("kmila_list_files", $"listed the files of project {projectId}", () => workspace.ListFilesAsync(projectId));

    [McpServerTool(Name = "kmila_read_file", ReadOnly = true)]
    [Description("Reads a project file as it is on disk (what a run uses), with its state against Kmila.")]
    public Task<AgentWorkspace.FileText> ReadFile(
        [Description("The project's id.")] int projectId,
        [Description("The file's path relative to the project folder, e.g. src/alu.vhd.")] string path) =>
        Call("kmila_read_file", $"read {path}", () => workspace.ReadFileAsync(projectId, path));

    [McpServerTool(Name = "kmila_write_file", Destructive = false)]
    [Description("Writes a project file on disk (a new one is created). Kmila does not take it by itself: the change shows to the user in «Changes outside Kmila» marked «Agent», and the user decides whether it stays. Runs read the disk, so kmila_simulate already sees it. Refused when the file has someone else's change still waiting for the user.")]
    public Task<AgentWorkspace.WriteResult> WriteFile(
        [Description("The project's id.")] int projectId,
        [Description("The file's path relative to the project folder.")] string path,
        [Description("The file's whole new text.")] string text) =>
        Call("kmila_write_file", $"wrote {path}", () => workspace.WriteFileAsync(projectId, path, text));

    [McpServerTool(Name = "kmila_simulate")]
    [Description("Runs a project's design on its files on disk (without the editor) and returns a summary: whether it ran cleanly (an engine error says where), the notices about forms GHDL rejects, the design's report messages, and each signal's final value. kmila_signal_values reads this run's waves.")]
    public Task<AgentWorkspace.RunSummary> Simulate(
        [Description("The project's id.")] int projectId,
        [Description("Simulated time in nanoseconds.")] long durationNs = 1000,
        [Description("The top entity (a testbench's to run it verbatim); default: the one Kmila picks.")] string? entity = null,
        [Description("System clock in MHz (default 50).")] int? clockMhz = null,
        [Description("Clocks to drive on input ports, e.g. [{\"port\":\"clk\",\"periodNs\":20}] (periodNs 0: the system clock).")] AgentWorkspace.ClockInput[]? clocks = null,
        [Description("Input changes, e.g. [{\"port\":\"rst\",\"timeNs\":0,\"value\":\"1\"},{\"port\":\"rst\",\"timeNs\":20,\"value\":\"0\"}].")] AgentWorkspace.StimulusInput[]? stimuli = null,
        CancellationToken cancellationToken = default) =>
        Call("kmila_simulate", $"ran project {projectId} for {durationNs} ns",
            () => workspace.SimulateAsync(projectId, entity, durationNs, clockMhz, clocks, stimuli, cancellationToken));

    [McpServerTool(Name = "kmila_signal_values", ReadOnly = true)]
    [Description("The values of one signal of the project's last kmila_simulate run over a window: its value at the start and each change inside.")]
    public Task<AgentWorkspace.SignalWindow> SignalValues(
        [Description("The project's id.")] int projectId,
        [Description("The signal's name, as kmila_simulate lists it.")] string signal,
        [Description("Window start in ns (default 0).")] double fromNs = 0,
        [Description("Window end in ns (default: the end of the run).")] double? toNs = null,
        [Description("At most this many changes (default 1000).")] int maxChanges = 1000) =>
        Call("kmila_signal_values", $"read {signal}", () => Task.FromResult(workspace.SignalValues(projectId, signal, fromNs, toNs, maxChanges)));

    [McpServerTool(Name = "kmila_editor")]
    [Description("Acts in Kmila's editor where the user sees it, on a project open there: open_file (path), show_view (view: code, blocks, circuit, visual, board), run or build (as pressing Run or Check, with the user's own run settings). Returns what was done; the results show in Kmila's panels.")]
    public Task<string> Editor(
        [Description("The project's id; it must be open in the editor (kmila_list_projects says).")] int projectId,
        [Description("open_file, show_view, run or build.")] string action,
        [Description("For open_file: the file's path relative to the project folder.")] string? path = null,
        [Description("For show_view: code, blocks, circuit, visual or board.")] string? view = null) =>
        Call("kmila_editor", $"{action} {path ?? view} in the editor", async () =>
        {
            var command = action.Trim().ToLowerInvariant() switch
            {
                "open_file" when !string.IsNullOrWhiteSpace(path) => new AgentUiCommand(AgentUiAction.OpenFile, Path: path),
                "open_file" => throw new AgentToolException("open_file needs path (relative to the project folder)"),
                "show_view" => new AgentUiCommand(AgentUiAction.ShowView, View: Enum.TryParse<EditorView>(view, ignoreCase: true, out var v) ? v
                    : throw new AgentToolException($"unknown view '{view}'; use code, blocks, circuit, visual or board")),
                "run" => new AgentUiCommand(AgentUiAction.Run),
                "build" => new AgentUiCommand(AgentUiAction.Build),
                _ => throw new AgentToolException($"unknown action '{action}'; use open_file, show_view, run or build"),
            };
            return await bridge.SendToEditorAsync(projectId, command) is { } why
                ? throw new AgentToolException(why)
                : $"done: {action} in project {projectId}'s editor";
        });

    // Every call: noted for the band, and a failure turned into the agent's error (rule 25; the stack goes to the log).
    private async Task<T> Call<T>(string tool, string summary, Func<Task<T>> work)
    {
        try
        {
            var result = await work();
            bridge.Record(tool, summary, ok: true);
            return result;
        }
        catch (Exception ex) when (ex is AgentToolException or Kmila.Shared.Services.Board.BoardHostException)
        {
            bridge.Record(tool, $"{summary}: {ex.Message}", ok: false);
            throw new McpException(ex.Message, ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "[Agents] {Tool} failed", tool);
            bridge.Record(tool, $"{summary}: internal error", ok: false);
            throw new McpException($"internal error in Kmila: {ex.GetType().Name}: {ex.Message}. Kmila's log (/logs) has where it failed.", ex);
        }
    }
}
