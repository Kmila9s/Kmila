using Kmila.Shared.Services.Files;
using Kmila.Shared.Data;
using Kmila.Shared.Interfaces;
using Kmila.Shared.Models;
using Kmila.Shared.Services;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Repositories;
/// <summary>
/// Repository for managing project files, implementing the <see cref="IRepository{T}"/> interface for <see cref="ProjectFile"/>.
/// Files can live in sub-directories — see <see cref="ProjectFile.DirectoryPath"/>. The repository keeps the DB row
/// and the file on disk in sync; create/move/delete operations propagate to both.
/// </summary>
public class ProjectFiles : IRepository<ProjectFile>
{
    // Logger for recording errors and diagnostic information
    private readonly ILogger<ProjectFiles> _logger;
    // Database context for accessing project file records
    private readonly ApplicationDbContext _applicationDbContext;
    // Cancellation token source for cooperative cancellation of file I/O operations
    private readonly CancellationTokenSource _cts = new();
    // Set before _cts is disposed: the session (circuit) that owned this instance has ended.
    private volatile bool _disposed;

    /// <summary>
    /// The token of this instance's file I/O; already cancelled once the instance is disposed (its session
    /// ended, e.g. the tab was reloaded or closed), when <c>_cts.Token</c> would throw instead.
    /// </summary>
    private CancellationToken IoToken => _disposed ? new CancellationToken(canceled: true) : _cts.Token;
    // Handle to the one-time DB init the constructor kicks off. Public async
    // methods `await` this before touching the DB so a slow init can't lose a
    // race with the first call. Same pattern as Projects.cs — session 10
    // fixed F-A-05, session 12 closed this latent copy in ProjectFiles.
    private readonly Task _initTask;
    // A file lives in two places, the disk and its row (the base the disk is compared with), and they change one after
    // the other. Whoever compares them in between takes Kmila's own write for a change made outside it, so every write
    // of the pair holds this gate, and so does the comparison that decides. It is shared by all sessions (tabs, agents):
    // they write the same files. Never held while asking the browser for something.
    private static readonly SemaphoreSlim DiskAndRow = new(1, 1);

    /// <summary>Enters <see cref="DiskAndRow"/>; disposing the result leaves it.</summary>
    private static async Task<GateLease> HoldDiskAndRowAsync()
    {
        await DiskAndRow.WaitAsync();
        return new GateLease();
    }

    private readonly struct GateLease : IDisposable
    {
        public void Dispose() => DiskAndRow.Release();
    }

    /// <summary>
    /// Gets the last error message that occurred.
    /// </summary>
    public string LastError { get; private set; } = string.Empty;

    /// <summary>
    /// Raised with a file's id when the user chose a version of it in «Changes outside Kmila» (UI2-F): its base and
    /// disk now hold that version, and whoever keeps the file's text in memory (the Visual's board) reloads it
    /// instead of saving its older copy over the choice.
    /// </summary>
    public event Action<int>? VersionChosen;
    /// <summary>
    /// Initializes a new instance of the <see cref="ProjectFiles"/> class.
    /// </summary>
    /// <summary>
    /// What the user reads when an operation fails (v3.2.4 J7): which operation, on what, and why —
    /// the exception's own message is the why; the stack goes to the log with the exception.
    /// </summary>
    private static string Failure(Exception ex, string operation, string? target) =>
        $"Could not {operation} \"{target}\": {ex.Message}";

    public ProjectFiles(ILogger<ProjectFiles> logger, ApplicationDbContext applicationDbContext)
    {
        _applicationDbContext = applicationDbContext;
        _logger = logger;
        _initTask = _applicationDbContext.InitDBAsync();
    }

    /// <summary>
    /// Normalizes a directory path: trims, replaces backslashes, strips leading/trailing
    /// slashes, and rejects path traversal segments. Empty result means project root.
    /// </summary>
    public static string NormalizeDirectoryPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var s = raw.Replace('\\', '/').Trim().Trim('/');
        if (string.IsNullOrEmpty(s)) return string.Empty;
        // Reject ".." traversal — easier than resolving a normalized form here.
        var segments = s.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(seg => seg == "." || seg == ".."))
            return string.Empty;
        return string.Join('/', segments);
    }

    /// <summary>Combines BasePath with the file's DirectoryPath and FileName for disk I/O.</summary>
    public static string GetDiskPath(string basePath, ProjectFile file)
        => GetDiskPath(basePath, file.DirectoryPath, file.FileName);

    /// <summary>Combines BasePath + (optional) directoryPath + fileName.</summary>
    private static string GetDiskPath(string basePath, string directoryPath, string fileName)
    {
        if (string.IsNullOrEmpty(directoryPath))
            return Path.Combine(basePath, fileName);
        // Translate forward slashes to OS separators via Combine on each segment.
        var parts = new List<string> { basePath };
        parts.AddRange(directoryPath.Split('/', StringSplitOptions.RemoveEmptyEntries));
        parts.Add(fileName);
        return Path.Combine(parts.ToArray());
    }

    private static string GetDiskDirectory(string basePath, string directoryPath)
    {
        if (string.IsNullOrEmpty(directoryPath)) return basePath;
        var parts = new List<string> { basePath };
        parts.AddRange(directoryPath.Split('/', StringSplitOptions.RemoveEmptyEntries));
        return Path.Combine(parts.ToArray());
    }

    /// <summary>
    /// Creates a new project file asynchronously. The parent directory is created on disk
    /// when missing so callers can write into a fresh sub-folder without a separate step.
    /// </summary>
    public async Task<bool> CreateAsync(ProjectFile file)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            var oldProject = await _applicationDbContext.Projects.FirstOrDefaultAsync(p => p.Id == file.Project.Id);
            if (oldProject == null)
            {
                LastError = "Project not found";
                return false;
            }

            file.DirectoryPath = NormalizeDirectoryPath(file.DirectoryPath);

            // Duplicate scoped to (project, directory, filename) — case-insensitive
            // so "Foo.vhd" and "foo.vhd" don't collide on case-insensitive filesystems.
            var oldFile = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p =>
                p.ProjectId == oldProject.Id &&
                p.DirectoryPath.ToLower().Equals(file.DirectoryPath.ToLower()) &&
                p.FileName.ToLower().Equals(file.FileName.ToLower()));
            if (oldFile != null)
            {
                LastError = "File exists in db";
                return false;
            }

            if (!Directory.Exists(oldProject.BasePath))
            {
                LastError = "Base path not found";
                return false;
            }

            var dirOnDisk = GetDiskDirectory(oldProject.BasePath, file.DirectoryPath);
            if (!Directory.Exists(dirOnDisk))
                Directory.CreateDirectory(dirOnDisk);

            string filePath = GetDiskPath(oldProject.BasePath, file);
            if (Directory.Exists(filePath))
            {
                LastError = "File already exists";
                return false;
            }

            file.ProjectId = oldProject.Id;
            // The database keeps exactly what the disk got: it is the base the disk is compared with (UI2-F).
            file.Content = DiskText(file.Content);
            await File.WriteAllTextAsync(filePath, file.Content);
            await _applicationDbContext.InsertAsync(file);
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "create the file", file.FileName);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Reads file content from disk; falls back to the DB-stored backup on failure.
    /// </summary>
    public async Task<ProjectFile> ReadFileContentAsync(ProjectFile projectFile, Project project)
    {
        string fileContent = string.Empty;
        try
        {
            fileContent = await File.ReadAllTextAsync(GetDiskPath(project.BasePath, projectFile), IoToken);
        }
        catch (Exception ex)
        {
            // On the browser head the disk is Kmila's mirror and can lag (MaterializeToDiskAsync); elsewhere a file
            // that cannot be read is news: the editor shows the last save and the check of changes outside Kmila
            // (ScanExternalChangesAsync) reports it as deleted, for the user to decide.
            // A read cut short because the session ended (prerender, reload) is not news either.
            _logger.Log(DiskIsMirror || ex is OperationCanceledException ? LogLevel.Debug : LogLevel.Warning, ex,
                "[ProjectFiles] could not read '{File}' from disk ({Reason}); showing the copy Kmila saved last",
                projectFile.FileName, ex.Message);
            // Disk read failed (file missing / permissions / etc). Fall back to
            // the DB-stored backup content cleanly — don't inject the error
            // message into the editor body. A caller-side banner / toast is the
            // right surface for that. Saving from the editor will re-create the
            // disk file from this content.
            fileContent = projectFile.Content ?? string.Empty;
        }
        return new()
        {
            Id = projectFile.Id,
            FileName = projectFile.FileName,
            DirectoryPath = projectFile.DirectoryPath,
            Content = fileContent,
            ProjectId = project.Id,
            Project = project
        };
    }

    /// <summary>
    /// Writes each file of <paramref name="project"/> that is missing on disk from the copy the
    /// database keeps (updated on every save), under <paramref name="project"/>.BasePath, creating
    /// directories as needed. Idempotent and best-effort per file (a single failure never aborts the rest).
    /// The source is the database, never the editor's copies in memory, which can be stale (UI2-C11,
    /// user decision 2026-12-13); a file already on disk is left as it is, so an edit made outside
    /// Kmila is never overwritten.
    ///
    /// Why this exists: on the Blazor WASM head the project tree lives in an in-memory
    /// (MEMFS) filesystem mirrored to OPFS. After a reload — or any time the mirror is
    /// incomplete — the editor still shows every file because
    /// <see cref="ReadFileContentAsync"/> falls back to the DB-stored Content, but the
    /// files are NOT physically on the FS. The simulation paths that read the design from
    /// disk (<c>SourceElaborator.ScanProject</c>, <c>ProgramBuilder.RunTestbenchAsync</c>)
    /// then only see whatever happens to be present, so a structural design whose
    /// sub-entities are missing elaborates to nothing and the waveform is all zeros.
    /// Rematerializing the DB-backed content to disk before a run closes that gap.
    /// </summary>
    public async Task MaterializeToDiskAsync(Project project)
    {
        await _initTask;
        if (project is null || string.IsNullOrEmpty(project.BasePath))
            return;
        List<ProjectFile> files;
        try
        {
            files = await _applicationDbContext.ProjectFiles.Where(f => f.ProjectId == project.Id).ToListAsync();
            if (!Directory.Exists(project.BasePath))
                Directory.CreateDirectory(project.BasePath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[ProjectFiles] MaterializeToDisk: could not read the files of project '{Project}' from the database or ensure its folder '{BasePath}'",
                project.Name, project.BasePath);
            return;
        }

        foreach (var file in files)
        {
            if (file is null || string.IsNullOrEmpty(file.FileName)) continue;
            try
            {
                var dirOnDisk = GetDiskDirectory(project.BasePath, file.DirectoryPath ?? string.Empty);
                if (!Directory.Exists(dirOnDisk))
                    Directory.CreateDirectory(dirOnDisk);
                var path = GetDiskPath(project.BasePath, file);
                if (File.Exists(path)) continue;
                await File.WriteAllTextAsync(path, file.Content ?? string.Empty, IoToken);
                _logger.LogInformation("[ProjectFiles] MaterializeToDisk: '{File}' was missing on disk; written from the database", path);
            }
            catch (Exception ex) when (_disposed && ex is OperationCanceledException or ObjectDisposedException)
            {
                // The session ended (reload, closed tab) while the files were being written: stop here.
                // The next run writes them again before it reads the design (SimulationControl).
                _logger.LogInformation("[ProjectFiles] MaterializeToDisk of project '{Project}' stopped at '{File}': the session ended",
                    project.Name, file.FileName);
                return;
            }
            catch (Exception ex)
            {
                // Best-effort: one unwritable file must not stop the rest from landing.
                _logger.LogWarning(ex, "[ProjectFiles] MaterializeToDisk: failed for '{File}'", file.FileName);
            }
        }
    }

    /// <summary>Not supported for project files; always throws.</summary>
    /// <param name="id">Ignored.</param>
    /// <returns>Never returns; throws <see cref="NotImplementedException"/>.</returns>
    public async Task<ProjectFile> GetByAsync(object id) { await Task.CompletedTask; throw new NotImplementedException(); }

    /// <summary>
    /// Updates a project file's content on disk and refreshes the DB backup.
    /// </summary>
    public async Task<bool> UpdateAsync(ProjectFile item) => (await SaveAsync(item)).Ok;

    /// <summary>
    /// Saves <paramref name="item"/>'s text, unless the disk no longer holds Kmila's last save (changed or deleted
    /// outside Kmila, UI2-F): then nothing is written and the result says what is there, for the user to decide
    /// (user decision 2026-12-21: Kmila never drops a change made outside it). Failures leave their reason in
    /// <see cref="LastError"/>.
    /// </summary>
    public Task<SaveResult> SaveAsync(ProjectFile item) => WriteGuardedAsync(item, item.Content, overwriteExternal: false);

    /// <summary>
    /// True where the project folder is only Kmila's mirror of the database (the browser head, whose files live in
    /// MEMFS/OPFS and can lag after a reload): nothing else writes that folder, so there are no changes from
    /// outside to look for, and a file missing there is written back (<see cref="RefreshMirrorAsync"/>).
    /// </summary>
    public static bool DiskIsMirror => OperatingSystem.IsBrowser();

    /// <summary>
    /// Where the disk is Kmila's mirror (<see cref="DiskIsMirror"/>), writes the files missing there from the
    /// database (<see cref="MaterializeToDiskAsync"/>); elsewhere the disk is the user's, and a missing file was
    /// deleted outside Kmila: the check of changes outside Kmila reports it and the user decides (UI2-F).
    /// </summary>
    public Task RefreshMirrorAsync(Project project) => DiskIsMirror ? MaterializeToDiskAsync(project) : Task.CompletedTask;

    // What a write puts on disk (and keeps as the base): an empty file was always written as a greeting.
    private static string DiskText(string? content) => string.IsNullOrEmpty(content) ? "Hello world!" : content;

    /// <summary>Splits a project-relative path ("rtl/alu.vhd") into its folder ("rtl", "" at the root) and file name.</summary>
    public static (string Dir, string Name) SplitPath(string relativePath)
    {
        var idx = relativePath.LastIndexOf('/');
        return idx < 0 ? (string.Empty, relativePath) : (NormalizeDirectoryPath(relativePath[..idx]), relativePath[(idx + 1)..]);
    }

    private async Task<SaveResult> WriteGuardedAsync(ProjectFile item, string? text, bool overwriteExternal)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            var oldFile = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p => p.Id == item.Id);
            if (oldFile == null)
            {
                LastError = "File not found, consider save it first";
                return new SaveResult(false);
            }
            string path = GetDiskPath(item.Project.BasePath, oldFile);
            if (!overwriteExternal && !DiskIsMirror)
            {
                string? onDisk = await ReadDiskAsync(path);
                var state = DiskSyncClassifier.Classify(oldFile.Content ?? string.Empty, onDisk, kmilaText: null);
                if (state != DiskSyncState.UpToDate)
                {
                    LastError = onDisk is null
                        ? $"'{path}' was deleted outside Kmila since it was last saved; nothing was written: restore it or remove it from the project in «Changes outside Kmila»"
                        : $"'{path}' changed outside Kmila since it was last saved; nothing was written so that change is not lost: choose a version in «Changes outside Kmila»";
                    _logger.LogWarning("[ProjectFiles] {Error}", LastError);
                    return new SaveResult(false, new ExternalChange(oldFile.RelativePath, oldFile.Id,
                        onDisk is null ? DiskSyncState.DeletedOutside : DiskSyncState.Conflict, oldFile.Content, onDisk, text));
                }
            }
            else if (!overwriteExternal && !File.Exists(path))
            {
                LastError = "File not found in disk";
                return new SaveResult(false);
            }
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            oldFile.Content = DiskText(text);
            await File.WriteAllTextAsync(path, oldFile.Content, IoToken);
            await _applicationDbContext.UpdateAsync(oldFile);
            item.Content = oldFile.Content;
            return new SaveResult(true);
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "save the file", item.FileName);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return new SaveResult(false);
    }

    /// <summary>
    /// «Keep Kmila's version» (UI2-F): writes <paramref name="text"/> over whatever the disk has now (or restores a
    /// file deleted outside Kmila) and keeps it as the base.
    /// </summary>
    public async Task<bool> KeepKmilaVersionAsync(ProjectFile file, string text)
    {
        if (!(await WriteGuardedAsync(file, text, overwriteExternal: true)).Ok) return false;
        VersionChosen?.Invoke(file.Id);
        return true;
    }

    /// <summary>
    /// «Use the disk's version» (UI2-F): the text on disk becomes the base; the disk is not written.
    /// </summary>
    public async Task<bool> AcceptDiskVersionAsync(ProjectFile file, string diskText)
    {
        await _initTask;
        LastError = string.Empty;
        try
        {
            using (await HoldDiskAndRowAsync())
            {
                var row = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p => p.Id == file.Id);
                if (row == null)
                {
                    LastError = $"'{file.FileName}' is no longer in the project";
                    return false;
                }
                row.Content = diskText;
                await _applicationDbContext.UpdateAsync(row);
            }
            file.Content = diskText;
            VersionChosen?.Invoke(file.Id);
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "take the disk's version of", file.FileName);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Compares every file of <paramref name="project"/> on disk with the base Kmila keeps (UI2-F) and returns the
    /// ones that differ: changed or deleted outside Kmila, and project text files
    /// (<see cref="FileTypes.IsProjectText"/>) added to the folder outside it, except those in
    /// <paramref name="ignore"/> (dot folders such as .git are not looked into). <paramref name="kmilaText"/>
    /// gives Kmila's own unsaved text of a file (null when it has none); it is asked only for a file whose disk
    /// differs from the base, where it can turn the change into a conflict. Empty where the disk is Kmila's mirror
    /// (<see cref="DiskIsMirror"/>). A file that cannot be read is reported in the log with its reason and skipped.
    /// </summary>
    public async Task<List<ExternalChange>> ScanExternalChangesAsync(Project project,
        Func<string, Task<string?>>? kmilaText = null, IReadOnlySet<string>? ignore = null)
    {
        await _initTask;
        var changes = new List<ExternalChange>();
        if (DiskIsMirror || project is null || string.IsNullOrEmpty(project.BasePath) || !Directory.Exists(project.BasePath))
            return changes;
        List<ProjectFile> rows;
        try { rows = await _applicationDbContext.ProjectFiles.Where(f => f.ProjectId == project.Id).ToListAsync(); }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[ProjectFiles] could not list the files of project '{Project}' to compare them with the disk: {Reason}",
                project.Name, ex.Message);
            return changes;
        }
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.FileName)) continue;
            listed.Add(row.RelativePath);
            if (await CompareAsync(project, row, kmilaText) is { } change) changes.Add(change);
        }
        foreach (var (path, rel) in ProjectTextFilesOnDisk(project.BasePath))
        {
            if (listed.Contains(rel) || ignore?.Contains(rel) == true) continue;
            if (await NewOutsideAsync(project, path, rel) is { } added) changes.Add(added);
        }
        return changes;
    }

    /// <summary>
    /// How one file of <paramref name="project"/> (<paramref name="relativePath"/>, '/' separators) stands against
    /// Kmila: its change outside Kmila, or null when it is up to date (or neither listed nor on disk). The same rule
    /// as <see cref="ScanExternalChangesAsync"/>, without looking at the rest of the project.
    /// </summary>
    public async Task<ExternalChange?> ExternalChangeOfAsync(Project project, string relativePath)
    {
        await _initTask;
        if (DiskIsMirror || project is null || string.IsNullOrEmpty(project.BasePath)) return null;
        var (dir, name) = SplitPath(relativePath);
        var row = await _applicationDbContext.ProjectFiles
            .FirstOrDefaultAsync(f => f.ProjectId == project.Id && f.FileName == name && f.DirectoryPath == dir);
        if (row is not null) return await CompareAsync(project, row, kmilaText: null);
        var path = Path.Combine(project.BasePath, relativePath);
        return File.Exists(path) ? await NewOutsideAsync(project, path, relativePath) : null;
    }

    /// <summary>The '/' relative paths of the files <paramref name="project"/> lists (their texts are not read).</summary>
    public async Task<List<string>> ListedPathsAsync(Project project)
    {
        await _initTask;
        var rows = await _applicationDbContext.ProjectFiles.Where(f => f.ProjectId == project.Id).ToListAsync();
        return [.. rows.Where(r => !string.IsNullOrEmpty(r.FileName)).Select(r => r.RelativePath)];
    }

    // A listed file against its base; null when up to date. A file that cannot be read is logged and skipped.
    // The first look takes no gate (nearly every file matches); one that differs is read again, row and disk, under
    // DiskAndRow, because the difference may be a write of Kmila's own that was half way.
    private async Task<ExternalChange?> CompareAsync(Project project, ProjectFile row, Func<string, Task<string?>>? kmilaText)
    {
        var path = GetDiskPath(project.BasePath, row);
        try
        {
            if (string.Equals(await ReadDiskAsync(path), row.Content ?? string.Empty, StringComparison.Ordinal)) return null;
            string? disk;
            using (await HoldDiskAndRowAsync())
            {
                int id = row.Id;
                if (await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(f => f.Id == id) is not { } now) return null;
                row = now;
                path = GetDiskPath(project.BasePath, row);
                disk = await ReadDiskAsync(path);
            }
            var rel = row.RelativePath;
            var baseText = row.Content ?? string.Empty;
            if (string.Equals(disk, baseText, StringComparison.Ordinal)) return null;
            var mine = kmilaText is null ? null : await kmilaText(rel);
            var state = DiskSyncClassifier.Classify(baseText, disk, mine);
            return state == DiskSyncState.UpToDate ? null : new ExternalChange(rel, row.Id, state, baseText, disk, mine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "[ProjectFiles] could not read '{Path}' to compare it with Kmila's copy: {Reason}", path, ex.Message);
            return null;
        }
    }

    // The text on disk now; null when there is no such file.
    private async Task<string?> ReadDiskAsync(string path) =>
        File.Exists(path) ? await File.ReadAllTextAsync(path, IoToken) : null;

    // A file on disk the project does not list; null when Kmila was creating, renaming or removing it (asked again under
    // DiskAndRow) and, logged, when it cannot be read.
    private async Task<ExternalChange?> NewOutsideAsync(Project project, string path, string rel)
    {
        try
        {
            using var gate = await HoldDiskAndRowAsync();
            var (dir, name) = SplitPath(rel.ToLower());
            var listed = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(f =>
                f.ProjectId == project.Id && f.FileName.ToLower() == name && f.DirectoryPath.ToLower() == dir);
            if (listed is not null || await ReadDiskAsync(path) is not { } text) return null;
            return new ExternalChange(rel, null, DiskSyncState.NewOutside, null, text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "[ProjectFiles] could not read '{Path}', found in the project folder: {Reason}", path, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// True when <paramref name="fullPath"/> is a project text file of <paramref name="basePath"/> outside dot folders:
    /// what the check of changes outside Kmila looks at (so .git activity does not set it off).
    /// </summary>
    public static bool IsWatchedProjectPath(string basePath, string fullPath)
    {
        var rel = Path.GetRelativePath(basePath, fullPath);
        if (rel.StartsWith("..", StringComparison.Ordinal)) return false;
        var parts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts[..^1].Any(p => p.StartsWith('.'))) return false;
        var name = parts[^1];
        // A folder created, renamed or deleted may hold project files: it counts unless it is a dot folder.
        return FileTypes.IsProjectText(name) || (!name.StartsWith('.') && Path.GetExtension(name).Length == 0);
    }

    // The project's text files on disk with their '/' relative paths, without looking into dot folders (.git, …).
    private IEnumerable<(string Path, string Rel)> ProjectTextFilesOnDisk(string basePath) =>
        FilesOnDisk(basePath, FileTypes.IsProjectText, (dir, ex) =>
            _logger.LogWarning(ex, "[ProjectFiles] could not list '{Dir}' to look for files added outside Kmila: {Reason}", dir, ex.Message));

    /// <summary>
    /// The files under <paramref name="basePath"/> that <paramref name="keep"/> accepts, with their '/' relative paths,
    /// without looking into dot folders (.git, …). A folder that cannot be listed is skipped and handed to
    /// <paramref name="unreadable"/> with the reason (the caller logs or reports it), the rest still counts.
    /// </summary>
    public static IEnumerable<(string Path, string Rel)> FilesOnDisk(string basePath, Func<string, bool> keep, Action<string, Exception> unreadable)
    {
        var pending = new Stack<string>();
        pending.Push(basePath);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            string[] files, dirs;
            try { files = Directory.GetFiles(dir); dirs = Directory.GetDirectories(dir); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unreadable(dir, ex);
                continue;
            }
            foreach (var f in files)
                if (keep(f)) yield return (f, Path.GetRelativePath(basePath, f).Replace('\\', '/'));
            foreach (var d in dirs)
                if (!Path.GetFileName(d).StartsWith('.')) pending.Push(d);
        }
    }

    /// <summary>
    /// Removes a project file from the database and the filesystem. Missing-on-disk is
    /// logged but does not fail the DB removal — a stale file is less bad than a zombie row.
    /// </summary>
    public async Task<bool> RemoveAsync(ProjectFile item)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            var existing = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p => p.Id == item.Id);
            if (existing == null)
            {
                LastError = "File not found in database";
                return false;
            }

            if (item.Project != null && !string.IsNullOrEmpty(item.Project.BasePath))
            {
                try
                {
                    var diskPath = GetDiskPath(item.Project.BasePath, existing);
                    if (File.Exists(diskPath))
                        File.Delete(diskPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"[ProjectFiles] Failed to delete file from disk (continuing with DB removal): {ex.Message}");
                }
            }

            await _applicationDbContext.DeleteAsync(existing);
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "delete the file", item.FileName);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Renames a project file on disk and updates the DB row. The file stays in the same
    /// directory — use <see cref="MoveAsync"/> to change its parent folder.
    /// </summary>
    public async Task<bool> RenameAsync(ProjectFile item, string newFileName)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            if (string.IsNullOrWhiteSpace(newFileName))
            {
                LastError = "File name is empty";
                return false;
            }
            newFileName = newFileName.Trim();
            // Forbid path separators in the new name — that's a Move, not a Rename.
            if (newFileName.Contains('/', System.StringComparison.Ordinal) || newFileName.Contains('\\', System.StringComparison.Ordinal))
            {
                LastError = "File name cannot contain path separators";
                return false;
            }

            var existing = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p => p.Id == item.Id);
            if (existing == null)
            {
                LastError = "File not found in database";
                return false;
            }

            if (string.Equals(existing.FileName, newFileName, StringComparison.OrdinalIgnoreCase))
                return true;

            var conflict = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p =>
                p.ProjectId == existing.ProjectId &&
                p.Id != existing.Id &&
                p.DirectoryPath.ToLower().Equals(existing.DirectoryPath.ToLower()) &&
                p.FileName.ToLower().Equals(newFileName.ToLower()));
            if (conflict != null)
            {
                LastError = "A file with that name already exists";
                return false;
            }

            if (item.Project != null && !string.IsNullOrEmpty(item.Project.BasePath))
            {
                var oldPath = GetDiskPath(item.Project.BasePath, existing);
                var newPath = GetDiskPath(item.Project.BasePath, existing.DirectoryPath, newFileName);
                if (File.Exists(oldPath))
                {
                    if (File.Exists(newPath))
                    {
                        LastError = "Target file already exists on disk";
                        return false;
                    }
                    File.Move(oldPath, newPath);
                }
            }

            existing.FileName = newFileName;
            await _applicationDbContext.UpdateAsync(existing);
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "rename the file", $"{item.FileName} → {newFileName}");
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Moves a file to a different sub-directory inside the same project. Creates the
    /// target folder on disk when missing. Empty path = project root.
    /// </summary>
    public async Task<bool> MoveAsync(ProjectFile item, string newDirectoryPath)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            var normalized = NormalizeDirectoryPath(newDirectoryPath);

            var existing = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p => p.Id == item.Id);
            if (existing == null)
            {
                LastError = "File not found in database";
                return false;
            }

            if (string.Equals(existing.DirectoryPath, normalized, StringComparison.OrdinalIgnoreCase))
                return true;

            var conflict = await _applicationDbContext.ProjectFiles.FirstOrDefaultAsync(p =>
                p.ProjectId == existing.ProjectId &&
                p.Id != existing.Id &&
                p.DirectoryPath.ToLower().Equals(normalized.ToLower()) &&
                p.FileName.ToLower().Equals(existing.FileName.ToLower()));
            if (conflict != null)
            {
                LastError = "A file with that name already exists in target folder";
                return false;
            }

            if (item.Project != null && !string.IsNullOrEmpty(item.Project.BasePath))
            {
                var basePath = item.Project.BasePath;
                var targetDir = GetDiskDirectory(basePath, normalized);
                if (!Directory.Exists(targetDir))
                    Directory.CreateDirectory(targetDir);

                var oldPath = GetDiskPath(basePath, existing);
                var newPath = GetDiskPath(basePath, normalized, existing.FileName);
                if (File.Exists(oldPath))
                {
                    if (File.Exists(newPath))
                    {
                        LastError = "Target file already exists on disk";
                        return false;
                    }
                    File.Move(oldPath, newPath);
                }
            }

            existing.DirectoryPath = normalized;
            await _applicationDbContext.UpdateAsync(existing);
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "move the file", $"{item.FileName} → {newDirectoryPath}");
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Creates an empty sub-directory under the project's BasePath. The DB has no concept of
    /// directories — this is purely a disk operation so the folder shows up in the tree even
    /// when it has no files yet.
    /// </summary>
    public async Task<bool> CreateDirectoryAsync(Project project, string directoryPath)
    {
        LastError = string.Empty;
        try
        {
            var normalized = NormalizeDirectoryPath(directoryPath);
            if (string.IsNullOrEmpty(normalized))
            {
                LastError = "Directory path is empty";
                return false;
            }
            if (string.IsNullOrEmpty(project.BasePath) || !Directory.Exists(project.BasePath))
            {
                LastError = "Base path not found";
                return false;
            }
            var fullPath = GetDiskDirectory(project.BasePath, normalized);
            if (Directory.Exists(fullPath))
            {
                LastError = "Directory already exists";
                return false;
            }
            Directory.CreateDirectory(fullPath);
            await Task.CompletedTask;
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "create the folder", directoryPath);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Recursively removes a sub-directory from disk and deletes every DB row whose
    /// DirectoryPath matches or is nested below it. Equivalent to "rm -rf".
    /// </summary>
    public async Task<bool> RemoveDirectoryAsync(Project project, string directoryPath)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            var normalized = NormalizeDirectoryPath(directoryPath);
            if (string.IsNullOrEmpty(normalized))
            {
                LastError = "Cannot remove project root";
                return false;
            }

            var prefix = normalized + "/";
            var rows = await _applicationDbContext.ProjectFiles
                .Where(p => p.ProjectId == project.Id)
                .ToListAsync();
            var toDelete = rows.Where(r =>
                string.Equals(r.DirectoryPath, normalized, StringComparison.OrdinalIgnoreCase) ||
                r.DirectoryPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var row in toDelete)
                await _applicationDbContext.DeleteAsync(row);

            if (!string.IsNullOrEmpty(project.BasePath))
            {
                var fullPath = GetDiskDirectory(project.BasePath, normalized);
                if (Directory.Exists(fullPath))
                {
                    try { Directory.Delete(fullPath, recursive: true); }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"[ProjectFiles] Failed to delete directory from disk: {ex.Message}");
                    }
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "delete the folder", directoryPath);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Renames a sub-directory and rewrites every nested file's DirectoryPath. Disk move first,
    /// then a single pass over matching DB rows.
    /// </summary>
    public async Task<bool> RenameDirectoryAsync(Project project, string oldPath, string newPath)
    {
        await _initTask;
        using var gate = await HoldDiskAndRowAsync();
        LastError = string.Empty;
        try
        {
            var oldNorm = NormalizeDirectoryPath(oldPath);
            var newNorm = NormalizeDirectoryPath(newPath);
            if (string.IsNullOrEmpty(oldNorm) || string.IsNullOrEmpty(newNorm))
            {
                LastError = "Invalid path";
                return false;
            }
            if (string.Equals(oldNorm, newNorm, StringComparison.OrdinalIgnoreCase)) return true;

            if (!string.IsNullOrEmpty(project.BasePath))
            {
                var oldDisk = GetDiskDirectory(project.BasePath, oldNorm);
                var newDisk = GetDiskDirectory(project.BasePath, newNorm);
                if (Directory.Exists(newDisk))
                {
                    LastError = "Target directory already exists";
                    return false;
                }
                if (Directory.Exists(oldDisk))
                {
                    var parent = Path.GetDirectoryName(newDisk);
                    if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                        Directory.CreateDirectory(parent);
                    Directory.Move(oldDisk, newDisk);
                }
            }

            var prefix = oldNorm + "/";
            var rows = await _applicationDbContext.ProjectFiles
                .Where(p => p.ProjectId == project.Id)
                .ToListAsync();
            foreach (var row in rows)
            {
                if (string.Equals(row.DirectoryPath, oldNorm, StringComparison.OrdinalIgnoreCase))
                {
                    row.DirectoryPath = newNorm;
                    await _applicationDbContext.UpdateAsync(row);
                }
                else if (row.DirectoryPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    row.DirectoryPath = newNorm + "/" + row.DirectoryPath.Substring(prefix.Length);
                    await _applicationDbContext.UpdateAsync(row);
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "rename the folder", $"{oldPath} → {newPath}");
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return false;
    }

    /// <summary>
    /// Returns disk metadata (size, dates, line count) for a file. Throws if the file
    /// is missing on disk — callers should catch and surface a friendly message.
    /// </summary>
    public static ProjectFileMetadata GetMetadata(ProjectFile file, Project project)
    {
        var path = GetDiskPath(project.BasePath, file);
        var info = new System.IO.FileInfo(path);
        long size = info.Exists ? info.Length : 0;
        DateTime created = info.Exists ? info.CreationTime : DateTime.MinValue;
        DateTime modified = info.Exists ? info.LastWriteTime : DateTime.MinValue;
        int lines = 0;
        if (info.Exists)
        {
            try { lines = File.ReadAllLines(path).Length; }
            catch { lines = -1; }
        }
        return new ProjectFileMetadata
        {
            FullPath = path,
            RelativePath = file.RelativePath,
            Exists = info.Exists,
            SizeBytes = size,
            CreatedUtc = created,
            ModifiedUtc = modified,
            LineCount = lines
        };
    }

    /// <summary>
    /// Lists every distinct directory path observed across the project's files. Useful for
    /// the tree UI when a folder was created via <see cref="CreateDirectoryAsync"/> but has
    /// no files yet — combine with on-disk enumeration.
    /// </summary>
    public async Task<List<string>> GetDirectoriesAsync(Project project)
    {
        await _initTask;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var rows = await _applicationDbContext.ProjectFiles
                .Where(p => p.ProjectId == project.Id)
                .ToListAsync();
            foreach (var r in rows)
            {
                if (string.IsNullOrEmpty(r.DirectoryPath)) continue;
                // Add every prefix so "src/cores/uart" implies "src" and "src/cores" too.
                var parts = r.DirectoryPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                for (int i = 1; i <= parts.Length; i++)
                    set.Add(string.Join('/', parts.Take(i)));
            }

            // Pick up empty directories that were created on disk but have no files yet.
            if (!string.IsNullOrEmpty(project.BasePath) && Directory.Exists(project.BasePath))
            {
                foreach (var dir in Directory.EnumerateDirectories(project.BasePath, "*", SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(project.BasePath, dir).Replace('\\', '/');
                    if (!string.IsNullOrEmpty(rel)) set.Add(rel);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[ProjectFiles] GetDirectoriesAsync: {ex.Message}");
        }
        return set.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// The record of the file named <paramref name="fileName"/> at the root of <paramref name="project"/>,
    /// or null. Only the record (with the database copy of its content): unlike
    /// <see cref="GetProjectFilesAsync"/> it reads no file from disk.
    /// </summary>
    public async Task<ProjectFile?> FindRootFileAsync(Project project, string fileName)
    {
        await _initTask;
        var named = await _applicationDbContext.ProjectFiles
            .Where(p => p.ProjectId == project.Id && p.FileName == fileName)
            .ToListAsync();
        return named.FirstOrDefault(p => NormalizeDirectoryPath(p.DirectoryPath).Length == 0);
    }

    /// <summary>
    /// Writes <paramref name="content"/> to <paramref name="existing"/>, or, when there is none, creates
    /// <paramref name="fileName"/> at the project's root with it. Returns the file as stored, or why it
    /// could not be written (the repository's reason, or the exception's; logged). The one way the UI
    /// keeps a metadata file of the project (the Visual's .kviz, the workbench's .kmila-layout.json).
    /// </summary>
    public async Task<(ProjectFile? File, string? Error)> WriteFileAsync(Project project, ProjectFile? existing, string fileName, string content)
    {
        try
        {
            if (existing is not null)
            {
                existing.Content = content;
                existing.Project = project;
                return await UpdateAsync(existing) ? (existing, null) : (null, LastError);
            }
            var created = new ProjectFile { FileName = fileName, DirectoryPath = string.Empty, Content = content, ProjectId = project.Id, Project = project };
            if (!await CreateAsync(created)) return (null, LastError);
            var stored = await FindRootFileAsync(project, fileName);
            if (stored is null) return (null, $"\"{fileName}\" was created but the project does not list it");
            stored.Project = project;
            return (stored, null);
        }
        catch (Exception ex)
        {
            var error = Failure(ex, "write the file", fileName);
            _logger.LogError(ex, "[ProjectFiles] {Error}", error);
            return (null, error);
        }
    }

    /// <summary>
    /// Gets a list of all project files for a given project asynchronously.
    /// </summary>
    public async Task<List<ProjectFile>> GetProjectFilesAsync(Project project)
    {
        await _initTask;
        LastError = string.Empty;
        try
        {
            var oldProject = await _applicationDbContext.Projects.FirstOrDefaultAsync(p => p.Id == project.Id);
            if (oldProject == null)
            {
                LastError = "Project not found";
                return new();
            }
            var projectFiles = await _applicationDbContext.ProjectFiles
                .Where(p => p.ProjectId == project.Id)
                .ToListAsync();
            var tasks = projectFiles.Select(p => ReadFileContentAsync(p, oldProject));
            return (await Task.WhenAll(tasks)).ToList();
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "list the files of the project", project.Name);
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return new();
    }

    /// <summary>
    /// Gets a list of all project files asynchronously.
    /// </summary>
    public async Task<List<ProjectFile>> GetListAsync()
    {
        await _initTask;
        LastError = string.Empty;
        try
        {
            return await _applicationDbContext.ProjectFiles.ToListAsync();
        }
        catch (Exception ex)
        {
            LastError = Failure(ex, "list the project files", "(all projects)");
            _logger.LogError(ex, "[ProjectFiles] {Error}", LastError);
        }
        return new();
    }

    /// <summary>Cancels and disposes the background cancellation source.</summary>
    public void Dispose()
    {
        _disposed = true;
        _cts?.Cancel();
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Disk metadata snapshot for a project file. Returned by
/// <see cref="ProjectFiles.GetMetadata"/>.
/// </summary>
public class ProjectFileMetadata
{
    /// <summary>Absolute path to the file on disk.</summary>
    public string FullPath { get; set; } = string.Empty;
    /// <summary>Project-relative path to the file.</summary>
    public string RelativePath { get; set; } = string.Empty;
    /// <summary>Whether the file currently exists on disk.</summary>
    public bool Exists { get; set; }
    /// <summary>File size in bytes.</summary>
    public long SizeBytes { get; set; }
    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedUtc { get; set; }
    /// <summary>UTC last-modified timestamp.</summary>
    public DateTime ModifiedUtc { get; set; }
    /// <summary>Number of lines in the file.</summary>
    public int LineCount { get; set; }

    /// <summary>Human-readable size: "1.4 KB", "23.0 MB", etc.</summary>
    public string SizeHuman
    {
        get
        {
            string[] units = { "B", "KB", "MB", "GB" };
            double s = SizeBytes;
            int u = 0;
            while (s >= 1024 && u < units.Length - 1) { s /= 1024; u++; }
            return $"{s:0.##} {units[u]}";
        }
    }
}
