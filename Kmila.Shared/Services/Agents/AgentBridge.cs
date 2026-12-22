using System.Collections.Concurrent;
using System.Security.Cryptography;
using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Services.Agents;

/// <summary>What an agent asks the open editor to do (UI2-F3).</summary>
public enum AgentUiAction
{
    /// <summary>Open a project file in a tab.</summary>
    OpenFile,
    /// <summary>Bring a view to the front (code, blocks, circuit, visual).</summary>
    ShowView,
    /// <summary>Press Run, as the user would.</summary>
    Run,
    /// <summary>Press Check (build), as the user would.</summary>
    Build,
}

/// <summary>A request for the open editor: <paramref name="Path"/> for <see cref="AgentUiAction.OpenFile"/>, <paramref name="View"/> for <see cref="AgentUiAction.ShowView"/>.</summary>
public sealed record AgentUiCommand(AgentUiAction Action, string? Path = null, EditorView? View = null);

/// <summary>One thing an agent did, for the band's log.</summary>
public sealed record AgentActivity(DateTimeOffset At, string Tool, string Summary, bool Ok);

/// <summary>
/// UI2-F3: the meeting point between an agent using Kmila (the <c>/mcp</c> endpoint of Kmila.Web) and the user's open
/// Kmila. One per process. It holds:
/// <list type="bullet">
/// <item>the access: whether agents are allowed (Settings › Agents, off by default), their token, and the user's
/// «Stop», which refuses every call until «Resume»;</item>
/// <item>what agents did (the band «An agent is using Kmila» shows it), and what each wrote, so the change appears in
/// «Changes outside Kmila» marked «Agent» and waits for the user's decision like any other;</item>
/// <item>the editors open on each project, so an agent can open a file, show a view or press Run where the user sees it.</item>
/// </list>
/// </summary>
public sealed class AgentBridge
{
    /// <summary>How long after its last call an agent still counts as using Kmila (the band stays on show).</summary>
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromMinutes(5);

    private const int MaxActivity = 50;
    private readonly object _gate = new();
    private readonly List<AgentActivity> _activity = [];
    private readonly ConcurrentDictionary<(int Project, string Path), string> _written = new(); // SHA-256 of what an agent wrote
    private readonly Dictionary<int, List<Func<AgentUiCommand, Task<string?>>>> _editors = [];
    private CancellationTokenSource _stop = new();
    private volatile string? _unavailable = "the agent settings have not been loaded yet (Kmila is starting); retry in a moment";

    /// <summary>Where this Kmila serves agents (<c>http://127.0.0.1:port/mcp</c>), or null in a host that does not (Settings hides the card).</summary>
    public string? EndpointUrl { get; set; }

    /// <summary>Whether the user allows agents (Settings › Agents).</summary>
    public bool Enabled { get; private set; }

    /// <summary>The token an agent presents (<c>Authorization: Bearer</c>); agents are refused without one.</summary>
    public string? Token { get; private set; }

    /// <summary>Whether the user stopped the agents from the band.</summary>
    public bool Stopped { get; private set; }

    /// <summary>When an agent last called a tool.</summary>
    public DateTimeOffset? LastSeen { get; private set; }

    /// <summary>Whether an agent is using Kmila now: it called within <see cref="ActiveWindow"/>, or the user stopped it.</summary>
    public bool InUse => Enabled && (Stopped || LastSeen is { } at && DateTimeOffset.UtcNow - at < ActiveWindow);

    /// <summary>Cancelled when the user stops the agents: the endpoint cuts the calls and streams in flight.</summary>
    public CancellationToken StopToken { get { lock (_gate) return _stop.Token; } }

    /// <summary>The latest things agents did, newest first.</summary>
    public IReadOnlyList<AgentActivity> Activity { get { lock (_gate) return [.. _activity]; } }

    /// <summary>Raised (on any thread) when the access, the log or the open editors change.</summary>
    public event Action? Changed;

    /// <summary>Applies the saved settings (at start, and when the user changes them).</summary>
    public void Configure(bool enabled, string? token)
    {
        Enabled = enabled;
        Token = string.IsNullOrWhiteSpace(token) ? null : token;
        _unavailable = null;
        if (!enabled) Stopped = false;
        Changed?.Invoke();
    }

    /// <summary>The saved settings could not be read: agents are refused with <paramref name="reason"/>.</summary>
    public void Fail(string reason)
    {
        Enabled = false;
        _unavailable = $"the agent settings could not be loaded ({reason}); agents stay off until they are set again in Settings › Agents";
        Changed?.Invoke();
    }

    /// <summary>Why an agent's call is refused now, or null when it may go on (the token is checked apart).</summary>
    public string? Refusal() =>
        _unavailable
        ?? (!Enabled ? "agents are off in this Kmila; the user turns them on in Settings › Agents"
            : Token is null ? "no agent token is set; the user generates one in Settings › Agents"
            : Stopped ? "the user stopped the agents from Kmila's band; they can go on when the user presses «Resume»"
            : null);

    /// <summary>The user's «Stop»: refuses every call and cuts the ones in flight, until <see cref="Resume"/>.</summary>
    public void Stop()
    {
        CancellationTokenSource old;
        lock (_gate)
        {
            Stopped = true;
            old = _stop;
            _stop = new CancellationTokenSource();
        }
        old.Cancel();
        old.Dispose();
        Record("kmila", "stopped by the user", ok: true);
    }

    /// <summary>The user's «Resume» after <see cref="Stop"/>.</summary>
    public void Resume()
    {
        Stopped = false;
        Record("kmila", "resumed by the user", ok: true);
    }

    /// <summary>Notes a call of <paramref name="tool"/> for the band's log.</summary>
    public void Record(string tool, string summary, bool ok)
    {
        lock (_gate)
        {
            _activity.Insert(0, new AgentActivity(DateTimeOffset.UtcNow, tool, summary, ok));
            if (_activity.Count > MaxActivity) _activity.RemoveRange(MaxActivity, _activity.Count - MaxActivity);
            if (tool != "kmila") LastSeen = DateTimeOffset.UtcNow;
        }
        Changed?.Invoke();
    }

    /// <summary>Notes that an agent wrote <paramref name="text"/> to <paramref name="relativePath"/> of the project.</summary>
    public void NoteWrite(int projectId, string relativePath, string text) => _written[(projectId, relativePath)] = Hash(text);

    /// <summary>
    /// Whether the disk's <paramref name="diskText"/> of the file is what an agent wrote last (the change is the
    /// agent's). Once something else replaced it, the agent's note is dropped.
    /// </summary>
    public bool WroteLast(int projectId, string relativePath, string? diskText)
    {
        var key = (projectId, relativePath);
        if (diskText is null || !_written.TryGetValue(key, out var hash)) return false;
        if (hash == Hash(diskText)) return true;
        _written.TryRemove(key, out _);
        return false;
    }

    /// <summary><paramref name="changes"/> with the agents' ones marked «Agent» (the same list when no agent wrote).</summary>
    public IReadOnlyList<Files.ExternalChange> Mark(int projectId, IReadOnlyList<Files.ExternalChange> changes) =>
        _written.IsEmpty ? changes : [.. changes.Select(c => c with { ByAgent = WroteLast(projectId, c.RelativePath, c.DiskText) })];

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    /// <summary>
    /// An editor open on <paramref name="projectId"/> takes the agents' requests (the newest one opened wins).
    /// <paramref name="handler"/> runs the command and returns why it could not, or null when done. Dispose to leave.
    /// </summary>
    public IDisposable AttachEditor(int projectId, Func<AgentUiCommand, Task<string?>> handler)
    {
        lock (_gate)
        {
            if (!_editors.TryGetValue(projectId, out var list)) _editors[projectId] = list = [];
            list.Add(handler);
        }
        Changed?.Invoke();
        return new Detach(this, projectId, handler);
    }

    /// <summary>Whether an editor is open on <paramref name="projectId"/>.</summary>
    public bool HasEditor(int projectId) { lock (_gate) return _editors.TryGetValue(projectId, out var l) && l.Count > 0; }

    /// <summary>Sends <paramref name="command"/> to the newest editor open on the project; returns why it was not done, or null.</summary>
    public async Task<string?> SendToEditorAsync(int projectId, AgentUiCommand command)
    {
        Func<AgentUiCommand, Task<string?>>? handler;
        lock (_gate) handler = _editors.TryGetValue(projectId, out var list) && list.Count > 0 ? list[^1] : null;
        if (handler is null)
            return $"project {projectId} is not open in Kmila's editor; the user opens it (or the agent reads and runs it without the editor)";
        return await handler(command).ConfigureAwait(false);
    }

    private sealed class Detach(AgentBridge bridge, int projectId, Func<AgentUiCommand, Task<string?>> handler) : IDisposable
    {
        public void Dispose()
        {
            lock (bridge._gate)
                if (bridge._editors.TryGetValue(projectId, out var list) && list.Remove(handler) && list.Count == 0)
                    bridge._editors.Remove(projectId);
            bridge.Changed?.Invoke();
        }
    }
}
