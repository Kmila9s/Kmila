using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Files;

/// <summary>
/// Watches folders for changes made outside the app (another editor, an agent, a sync tool) and raises one
/// debounced notification per burst of events: editors often save as write + rename, and a tool may touch
/// many files at once. The one watcher of the app: the user-asset folders (<see cref="UserAssetStore"/>) and
/// the open project's folder (UI2-F, changes outside Kmila) use it.
/// </summary>
public sealed class FolderWatcher : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly Action _onChange;
    private readonly TimeSpan _debounce;
    private readonly ILogger _logger;
    private readonly string _owner;
    private readonly object _gate = new();
    private Timer? _timer;
    private bool _disposed;

    private FolderWatcher(Action onChange, TimeSpan debounce, ILogger logger, string owner)
    {
        _onChange = onChange;
        _debounce = debounce;
        _logger = logger;
        _owner = owner;
    }

    /// <summary>
    /// Starts watching <paramref name="folders"/> and calls <paramref name="onChange"/> (on a pool thread)
    /// <paramref name="debounce"/> after the last event of a burst. Null in the browser, which has no
    /// file-change notifications (<see cref="FileSystemWatcher"/> throws there): callers check on their own
    /// moments instead (focus, save, run). A folder that cannot be watched is logged with its reason and
    /// skipped; the others are still watched. <paramref name="relevant"/>, when given, keeps only the events whose
    /// full path it accepts (e.g. no .git activity).
    /// </summary>
    public static FolderWatcher? Start(IEnumerable<string> folders, bool includeSubdirectories, TimeSpan debounce,
        Action onChange, ILogger logger, string owner, Func<string, bool>? relevant = null)
    {
        if (OperatingSystem.IsBrowser()) return null;
        var watcher = new FolderWatcher(onChange, debounce, logger, owner);
        foreach (var dir in folders)
        {
            try
            {
                var w = new FileSystemWatcher(dir)
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite |
                                   NotifyFilters.Size | NotifyFilters.CreationTime,
                    IncludeSubdirectories = includeSubdirectories,
                };
                FileSystemEventHandler touch = (_, e) => { if (relevant?.Invoke(e.FullPath) != false) watcher.Touch(); };
                w.Created += touch;
                w.Deleted += touch;
                w.Changed += touch;
                w.Renamed += (_, e) =>
                {
                    if (relevant is null || relevant(e.FullPath) || relevant(e.OldFullPath)) watcher.Touch();
                };
                w.Error += (_, e) => logger.LogWarning(e.GetException(),
                    "[{Owner}] the watcher of '{Dir}' lost events (its buffer overflowed or the folder went away); the next check reads the folder again",
                    owner, dir);
                w.EnableRaisingEvents = true;
                watcher._watchers.Add(w);
            }
            catch (Exception ex)
            {
                // Sandboxed targets (older Android) or a missing folder: no live updates for this folder; the
                // caller's own checks still run.
                logger.LogWarning(ex, "[{Owner}] could not watch '{Dir}' for changes made outside the app: {Reason}",
                    owner, dir, ex.Message);
            }
        }
        return watcher;
    }

    private void Touch()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _timer ??= new Timer(_ => Fire(), null, Timeout.Infinite, Timeout.Infinite);
            _timer.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private void Fire()
    {
        if (_disposed) return;
        try { _onChange(); }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[{Owner}] the handler of a folder change threw: {Reason}", _owner, ex.Message);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
        foreach (var w in _watchers)
        {
            try { w.Dispose(); }
            catch (Exception ex)
            {
                // A broken watcher must not fail teardown; the others are still disposed.
                _logger.LogWarning(ex, "[{Owner}] a file watcher could not be disposed: {Reason}", _owner, ex.Message);
            }
        }
        _watchers.Clear();
    }
}
