using Interpreter.Engine.Models;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Kmila.Shared.Services.Api;
using Kmila.Shared.Services.Files;
using Kmila.Shared.Services.Vcd;
using Parser.Models;

namespace Kmila.Shared.Services.Agents;

/// <summary>A tool's failure the agent can act on: the message says what, where and why (rule 25).</summary>
public sealed class AgentToolException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// UI2-F3: what an agent does with the user's projects, through the same repositories as the editor. Reading shows the
/// disk (what a run uses). Writing never goes around the user: the text goes to disk only, the change shows in
/// «Changes outside Kmila» marked «Agent», and the user decides whether it stays (F1); a file with a change still
/// waiting for that decision is not written over. Runs are headless, on the files on disk.
/// </summary>
public sealed class AgentWorkspace(Projects projects, ProjectFiles files, AgentBridge bridge, AgentRunCache runs)
{
    /// <summary>A project of the user.</summary>
    public sealed record ProjectInfo(int Id, string Name, string Folder, bool OpenInEditor);

    /// <summary>A file of a project and how it stands against Kmila (<c>UpToDate</c> or a pending change).</summary>
    public sealed record FileInfo(string Path, string State, bool ByAgent);

    /// <summary>A file's text on disk and whether a change of it waits for the user.</summary>
    public sealed record FileText(string Path, string Text, string State);

    /// <summary>The outcome of a write.</summary>
    public sealed record WriteResult(string Path, bool NewFile, string Note);

    /// <summary>A clock driven on an input port.</summary>
    public sealed record ClockInput(string Port, double PeriodNs);

    /// <summary>An input change: <paramref name="Value"/> as written in VHDL ('1', "0101", x"3F", 12).</summary>
    public sealed record StimulusInput(string Port, int TimeNs, string Value);

    /// <summary>A signal at the end of a run.</summary>
    public sealed record SignalSummary(string Name, int Width, string? FinalValue, int Changes);

    /// <summary>A run's summary.</summary>
    public sealed record RunSummary(string Entity, bool Ok, string? EngineError, double DurationNs, long WallMs,
        IReadOnlyList<string> Notices, IReadOnlyList<string> Reports, IReadOnlyList<SignalSummary> Signals);

    /// <summary>One value change.</summary>
    public sealed record Change(double TimeNs, string Value);

    /// <summary>A signal's values over a window of the last run.</summary>
    public sealed record SignalWindow(string Signal, int Width, double FromNs, double ToNs, string? ValueAtStart,
        IReadOnlyList<Change> Changes, bool Truncated);

    /// <summary>The user's projects.</summary>
    public async Task<IReadOnlyList<ProjectInfo>> ListProjectsAsync()
    {
        var list = await projects.GetListAsync();
        if (list.Count == 0 && !string.IsNullOrEmpty(projects.LastError))
            throw new AgentToolException($"the projects could not be listed: {projects.LastError}");
        return [.. list.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new ProjectInfo(p.Id, p.Name, p.BasePath, bridge.HasEditor(p.Id)))];
    }

    /// <summary>The files of a project, with the changes that wait for the user (added outside Kmila included).</summary>
    public async Task<IReadOnlyList<FileInfo>> ListFilesAsync(int projectId)
    {
        var project = await ProjectAsync(projectId);
        var listed = await files.ListedPathsAsync(project);
        var pending = bridge.Mark(projectId, await files.ScanExternalChangesAsync(project)).ToDictionary(c => c.RelativePath, StringComparer.Ordinal);
        var paths = listed.Concat(pending.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        return [.. paths.Select(p => pending.TryGetValue(p, out var c)
            ? new FileInfo(p, c.State.ToString(), c.ByAgent)
            : new FileInfo(p, nameof(DiskSyncState.UpToDate), false))];
    }

    /// <summary>A file's text on disk.</summary>
    public async Task<FileText> ReadFileAsync(int projectId, string path)
    {
        var project = await ProjectAsync(projectId);
        var (rel, full) = Resolve(project, path);
        if (!File.Exists(full))
            throw new AgentToolException($"'{rel}' is not on disk in project '{project.Name}' ({project.BasePath}); kmila_list_files lists its files");
        string text;
        try { text = await File.ReadAllTextAsync(full); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AgentToolException($"'{full}' could not be read: {ex.Message}", ex);
        }
        var change = await files.ExternalChangeOfAsync(project, rel);
        return new FileText(rel, text, change?.State.ToString() ?? nameof(DiskSyncState.UpToDate));
    }

    /// <summary>
    /// Writes <paramref name="text"/> to the file on disk (a new file is created) without touching what Kmila keeps:
    /// the change waits for the user in «Changes outside Kmila», marked «Agent». Refused when the file already has a
    /// change that is not this agent's and waits for the user, so no one's change is lost.
    /// </summary>
    public async Task<WriteResult> WriteFileAsync(int projectId, string path, string text)
    {
        var project = await ProjectAsync(projectId);
        var (rel, full) = Resolve(project, path);
        if (!FileTypes.IsProjectText(rel))
            throw new AgentToolException($"'{rel}' is not a project text file Kmila edits (HDL sources, .kviz, .bvhdl, .md, …); nothing was written");
        var waiting = await files.ExternalChangeOfAsync(project, rel);
        if (waiting is not null && !bridge.WroteLast(projectId, rel, waiting.DiskText))
            throw new AgentToolException(
                $"'{rel}' has a change ({waiting.State}) that waits for the user's decision in «Changes outside Kmila»; nothing was written so " +
                "that change is not lost. Ask the user to choose a version, then read the file again.");
        bool isNew = !File.Exists(full);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AgentToolException($"'{full}' could not be written: {ex.Message}", ex);
        }
        bridge.NoteWrite(projectId, rel, text);
        return new WriteResult(rel, isNew, isNew
            ? "created on disk; it shows in «Changes outside Kmila» as the agent's new file until the user adds it to the project"
            : "written on disk; it shows in «Changes outside Kmila» as the agent's change until the user keeps it. Runs use the disk, so they already see it");
    }

    /// <summary>Runs the project's design on the files on disk, as the API's headless run; its waves stay for <see cref="SignalValues"/>.</summary>
    public async Task<RunSummary> SimulateAsync(int projectId, string? entity, long durationNs, int? clockMhz,
        IReadOnlyList<ClockInput>? clocks, IReadOnlyList<StimulusInput>? stimuli, CancellationToken cancellationToken)
    {
        var project = await ProjectAsync(projectId);
        if (durationNs <= 0) throw new AgentToolException($"durationNs must be positive (got {durationNs})");
        if (string.IsNullOrEmpty(project.BasePath) || !Directory.Exists(project.BasePath))
            throw new AgentToolException($"project '{project.Name}' has no folder on disk ({project.BasePath}); it cannot run here");
        var options = new HeadlessRunOptions
        {
            EntryPoint = string.IsNullOrWhiteSpace(entity) ? null : entity,
            TotalNs = durationNs,
            SystemClockMhz = clockMhz ?? 0,
            PortMoments = Moments(stimuli),
            Stimulus = StimulusOptions.Declared(InitialValuePolicy.Lrm,
                [.. (clocks ?? []).Select(c => new ClockSpec(c.Port, c.PeriodNs))], null),
            WallTimeoutMs = 120_000,
        };
        HeadlessRunResult result;
        try { result = await HeadlessSimulator.RunProjectAsync(project.BasePath, options).WaitAsync(cancellationToken); }
        catch (Kmila.Frontend.DesignLoadException ex)
        {
            throw new AgentToolException($"the design did not load, nothing ran: {ex.Diagnostics[^1].Format(ex.File)}", ex);
        }
        catch (Exception ex) when (ex is ISourcePosition)
        {
            throw new AgentToolException($"the design did not load, nothing ran: {Diagnostic.Describe(ex, (ex as ParserException)?.File ?? project.Name, null)}", ex);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            throw new AgentToolException($"the design could not run: {ex.Message}", ex);
        }

        var name = result.Design.Name;
        var vcd = VcdReader.Parse(result.History.ExportToVcd(name));
        runs.Keep(projectId, vcd, (long)result.Config.DurationFs);
        return new RunSummary(name, result.EngineError is null, result.EngineError,
            result.Config.DurationFs / (double)FsPerNs, result.DurationMs,
            [.. result.Notices.Select(n => n.Format(n.File ?? name))],
            [.. result.Log.Where(l => l.StartsWith("[report] ", StringComparison.Ordinal)).Select(l => l["[report] ".Length..])],
            [.. vcd.Signals.Select(s => new SignalSummary(s.DisplayName, s.Width, s.Transitions.Count == 0 ? null : s.Transitions[^1].Value, s.Transitions.Count))]);
    }

    /// <summary>The values of <paramref name="signal"/> in the last run of the project, from <paramref name="fromNs"/> to <paramref name="toNs"/> (null: the end).</summary>
    public SignalWindow SignalValues(int projectId, string signal, double fromNs, double? toNs, int maxChanges)
    {
        var (vcd, durationFs) = runs.Last(projectId)
            ?? throw new AgentToolException($"project {projectId} has no kept run (none since Kmila started, or {AgentRunCache.Capacity} other projects ran after it); call kmila_simulate first");
        var track = vcd.Signals.FirstOrDefault(s => string.Equals(s.DisplayName, signal, StringComparison.OrdinalIgnoreCase))
            ?? (vcd.ByName.TryGetValue(signal, out var byName) ? byName : null)
            ?? throw new AgentToolException($"the last run has no signal '{signal}'; it has: {string.Join(", ", vcd.Signals.Select(s => s.DisplayName))}");
        if (maxChanges < 1) throw new AgentToolException($"maxChanges must be at least 1 (got {maxChanges})");
        long from = (long)(fromNs * FsPerNs), to = toNs is { } t ? (long)(t * FsPerNs) : durationFs;
        if (to < from) throw new AgentToolException($"the window ends ({toNs} ns) before it starts ({fromNs} ns)");
        var inside = track.Transitions.Where(c => c.TimeFs > from && c.TimeFs <= to).ToList();
        string? start = track.Transitions.LastOrDefault(c => c.TimeFs <= from) is { Value: { } v } ? v : null;
        return new SignalWindow(track.DisplayName, track.Width, fromNs, to / (double)FsPerNs, start,
            [.. inside.Take(maxChanges).Select(c => new Change(c.TimeFs / (double)FsPerNs, c.Value))], inside.Count > maxChanges);
    }

    private const long FsPerNs = Interpreter.Vhdl.Models.PhysicalTime.FsPerNs;

    private async Task<Project> ProjectAsync(int projectId)
    {
        var project = await projects.GetByAsync(projectId);
        if (project is null || project.Id != projectId)
            throw new AgentToolException($"there is no project {projectId}" +
                (string.IsNullOrEmpty(projects.LastError) ? "" : $" ({projects.LastError})") + "; kmila_list_projects lists them");
        return project;
    }

    /// <summary>The full path of a project file that exists on disk (UI2-G2: a pin map, a .kbit), kept inside the project's folder.</summary>
    public async Task<string> FileOnDiskAsync(int projectId, string path)
    {
        var project = await ProjectAsync(projectId);
        var (rel, full) = Resolve(project, path);
        return File.Exists(full) ? full
            : throw new AgentToolException($"project '{project.Name}' has no file '{rel}' on disk ({project.BasePath}); kmila_list_files lists its files");
    }

    /// <summary>
    /// The design unit <paramref name="top"/> of the project's HDL files on disk, as written (UI2-G2: what a pin map is
    /// checked against; flattening would dissolve its instances, the board's blocks among them).
    /// </summary>
    public async Task<Board.BoardDesign> BoardDesignAsync(int projectId, string top)
    {
        var project = await ProjectAsync(projectId);
        var files = Directory.EnumerateFiles(project.BasePath, "*", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(project.BasePath, f).Replace('\\', '/').Split('/').Any(s => s.StartsWith('.')));
        var hierarchy = Kmila.Frontend.DesignHierarchy.Load(files);
        var units = hierarchy.DesignUnits.Where(u => u.HasBody).ToList();
        var unit = units.FirstOrDefault(u => string.Equals(u.Name, top, StringComparison.Ordinal))
            ?? throw new AgentToolException($"project '{project.Name}' has no entity '{top}' with an architecture; it has {(units.Count == 0 ? "none" : string.Join(", ", units.Select(u => u.Name)))}");
        return Board.BoardDesign.Of(unit.Name, unit.Design);
    }

    /// <summary>A path as an agent gives it, as Kmila keeps it: '/' separators, no leading '/'.</summary>
    public static string NormalizePath(string? path) => (path ?? "").Replace('\\', '/').Trim().TrimStart('/');

    // The project-relative path ('/' separators) and its full path, which must stay inside the project's folder.
    private static (string Relative, string Full) Resolve(Project project, string path)
    {
        var rel = NormalizePath(path);
        if (rel.Length == 0) throw new AgentToolException("give a file path relative to the project folder, e.g. src/alu.vhd");
        var root = Path.GetFullPath(project.BasePath);
        var full = Path.GetFullPath(Path.Combine(root, rel));
        if (!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new AgentToolException($"'{path}' is outside project '{project.Name}' ({root}); paths are relative to the project folder");
        if (rel.Split('/').Any(part => part.StartsWith('.')))
            throw new AgentToolException($"'{rel}' is inside a hidden folder or is a hidden file; Kmila does not edit those");
        return (Path.GetRelativePath(root, full).Replace('\\', '/'), full);
    }

    // Per-port, time-sorted moments for the stimulus builder (as the API's run does).
    private static List<PortMomentConfiguration>? Moments(IReadOnlyList<StimulusInput>? stimuli) =>
        stimuli is not { Count: > 0 } ? null
        : [.. stimuli.GroupBy(s => s.Port, StringComparer.OrdinalIgnoreCase).Select(g => new PortMomentConfiguration
        {
            PortName = g.Key,
            Values = [.. g.OrderBy(s => s.TimeNs).Select(s => new PortMomentValue { Time = s.TimeNs, TimeScale = "NS", Value = s.Value })],
        })];
}

/// <summary>
/// The last run of the projects an agent ran most recently (UI2-F3), for reading their signals without running again.
/// Only <see cref="Capacity"/> projects are kept; the one run longest ago leaves first.
/// </summary>
public sealed class AgentRunCache
{
    /// <summary>How many projects' last runs are kept.</summary>
    public const int Capacity = 4;

    private readonly object _gate = new();
    private readonly List<(int Project, VcdDocument Vcd, long DurationFs)> _runs = [];

    /// <summary>Keeps the run of <paramref name="projectId"/> (replacing the one before).</summary>
    public void Keep(int projectId, VcdDocument vcd, long durationFs)
    {
        lock (_gate)
        {
            _runs.RemoveAll(r => r.Project == projectId);
            _runs.Add((projectId, vcd, durationFs));
            if (_runs.Count > Capacity) _runs.RemoveAt(0);
        }
    }

    /// <summary>The last run of <paramref name="projectId"/>, if it is still kept.</summary>
    public (VcdDocument Vcd, long DurationFs)? Last(int projectId)
    {
        lock (_gate)
            return _runs.FindLastIndex(r => r.Project == projectId) is var i and >= 0 ? (_runs[i].Vcd, _runs[i].DurationFs) : null;
    }
}
