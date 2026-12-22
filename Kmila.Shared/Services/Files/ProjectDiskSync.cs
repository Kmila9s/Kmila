using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Files;

/// <summary>
/// The changes outside Kmila of one open project (UI2-F, user decision 2026-12-21): it watches the project folder,
/// keeps the list of files whose disk version differs from Kmila's (<see cref="ProjectFiles.ScanExternalChangesAsync"/>)
/// and applies the version the user picks for each. Nothing is applied by itself. The page that shows the project
/// owns one, gives it Kmila's unsaved texts and keeps its own views (tabs, file list, the Visual) in step with
/// what <see cref="ApplyAsync"/> returns.
/// </summary>
public sealed class ProjectDiskSync : IDisposable
{
    private readonly ProjectFiles _files;
    private readonly Project _project;
    private readonly HashSet<string> _ignored = new(StringComparer.OrdinalIgnoreCase);
    private FolderWatcher? _watcher;
    private bool _scanning, _again;

    /// <summary>Creates the sync of <paramref name="project"/>; <see cref="Watch"/> starts the live updates.</summary>
    public ProjectDiskSync(ProjectFiles files, Project project, Agents.AgentBridge? agents = null)
    {
        _files = files;
        _project = project;
        _agents = agents;
    }

    private readonly Agents.AgentBridge? _agents;

    /// <summary>The files that differ, from the last check.</summary>
    public IReadOnlyList<ExternalChange> Changes { get; private set; } = [];

    /// <summary>
    /// True when the folder is watched live; otherwise (the browser, a folder that cannot be watched) the page
    /// checks on its own moments: focus, save, run.
    /// </summary>
    public bool IsWatching => _watcher is not null;

    /// <summary>Starts watching the project folder: <paramref name="onFolderChanged"/> runs (on a pool thread) after a burst of changes to its project files.</summary>
    public void Watch(Action onFolderChanged, ILogger logger)
    {
        _watcher?.Dispose();
        _watcher = null;
        if (ProjectFiles.DiskIsMirror || string.IsNullOrEmpty(_project.BasePath) || !Directory.Exists(_project.BasePath)) return;
        var basePath = _project.BasePath;
        _watcher = FolderWatcher.Start([basePath], includeSubdirectories: true, TimeSpan.FromMilliseconds(300),
            onFolderChanged, logger, nameof(ProjectDiskSync), full => ProjectFiles.IsWatchedProjectPath(basePath, full));
    }

    /// <summary>
    /// Checks the folder again (<paramref name="kmilaText"/>: Kmila's unsaved text of a file, null when none). A check
    /// asked while one runs is folded into one more run after it. True when the list changed.
    /// </summary>
    public async Task<bool> RefreshAsync(Func<string, Task<string?>> kmilaText)
    {
        if (_scanning) { _again = true; return false; }
        _scanning = true;
        bool changed = false;
        try
        {
            do
            {
                _again = false;
                IReadOnlyList<ExternalChange> found = await _files.ScanExternalChangesAsync(_project, kmilaText, _ignored);
                if (_agents is not null) found = _agents.Mark(_project.Id, found);
                if (!SameAs(found)) { Changes = found; changed = true; }
            } while (_again);
        }
        finally { _scanning = false; }
        return changed;
    }

    // Same files, states and texts (reference first: an unchanged file's text is the same string read again only
    // when it changed, so the ordinal comparison is cheap in the common case).
    private bool SameAs(IReadOnlyList<ExternalChange> found) =>
        found.Count == Changes.Count && found.Zip(Changes).All(p => p.First == p.Second);

    /// <summary>What <see cref="ApplyAsync"/> did, for the page to follow.</summary>
    /// <param name="Ok">Whether the choice was applied.</param>
    /// <param name="Error">Why not (the repository's reason), when it was not.</param>
    /// <param name="File">The project's file it was applied to (null for a file added or ignored).</param>
    /// <param name="Text">The file's text now (its new base), when it has one.</param>
    /// <param name="ReplaceEditorText">Whether the open tabs must show <paramref name="Text"/> (it is not what they hold).</param>
    /// <param name="FilesChanged">Whether files were added to or removed from the project.</param>
    public sealed record Applied(bool Ok, string? Error = null, ProjectFile? File = null, string? Text = null,
        bool ReplaceEditorText = false, bool FilesChanged = false);

    /// <summary>
    /// Applies the user's choice for one file. <paramref name="file"/> is the project's file of the change (null for
    /// a file added outside Kmila).
    /// </summary>
    public async Task<Applied> ApplyAsync(ExternalResolutionRequest request, ProjectFile? file)
    {
        var change = request.Change;
        if (file is not null) file.Project = _project;
        if (file is null && request.Resolution is not (ExternalResolution.AddToProject or ExternalResolution.Ignore))
            return new Applied(false, $"'{change.RelativePath}' is no longer in the project; open the project again to refresh the list");
        switch (request.Resolution)
        {
            case ExternalResolution.UseDisk:
                var disk = change.DiskText ?? string.Empty;
                return await _files.AcceptDiskVersionAsync(file!, disk)
                    ? new Applied(true, File: file, Text: disk, ReplaceEditorText: true)
                    : Failed();
            case ExternalResolution.KeepKmila:
            case ExternalResolution.Combine:
                bool combine = request.Resolution == ExternalResolution.Combine;
                var text = (combine ? request.Combined ?? change.DiskText : change.Mine) ?? string.Empty;
                return await _files.KeepKmilaVersionAsync(file!, text)
                    ? new Applied(true, File: file, Text: file!.Content, ReplaceEditorText: combine)
                    : Failed();
            case ExternalResolution.RemoveFromProject:
                return await _files.RemoveAsync(file!) ? new Applied(true, File: file, FilesChanged: true) : Failed();
            case ExternalResolution.AddToProject:
                var (dir, name) = ProjectFiles.SplitPath(change.RelativePath);
                return await _files.CreateAsync(new ProjectFile
                {
                    FileName = name, DirectoryPath = dir, Content = change.DiskText ?? string.Empty,
                    ProjectId = _project.Id, Project = _project,
                }) ? new Applied(true, FilesChanged: true) : Failed();
            case ExternalResolution.Ignore:
                _ignored.Add(change.RelativePath);
                return new Applied(true);
            default:
                return new Applied(false, $"unknown choice {request.Resolution}");
        }
    }

    private Applied Failed() => new(false, _files.LastError);

    /// <inheritdoc/>
    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }
}
