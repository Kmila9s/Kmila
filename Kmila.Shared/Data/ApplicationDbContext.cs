using Microsoft.Extensions.Logging;
using Kmila.Shared.Models;
using Kmila.Shared.Models.Practice;
using SQLite;

namespace Kmila.Shared.Data;
/// <summary>
/// Represents the application's database context for interacting with the SQLite database.
/// It provides access to the tables for projects, project files, and application settings.
/// </summary>
public class ApplicationDbContext : SQLiteAsyncConnection
{
    /// <summary>
    /// Static event raised when a setting value changes.
    /// Components can subscribe to react to configuration changes.
    /// </summary>
    public static event Action<string>? StaticOnValueChanged;

    /// <summary>
    /// Logger — flows to the in-app Logs page via InMemoryLoggerProvider.
    /// Optional at construction time so the MAUI/Web DI factories that don't
    /// inject one fall back to a no-op.
    /// </summary>
    private readonly Microsoft.Extensions.Logging.ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationDbContext"/> class.
    /// </summary>
    /// <param name="path">The database file path.</param>
    /// <param name="logger">Optional logger (NullLogger fallback when omitted).</param>
    public ApplicationDbContext(string path, Microsoft.Extensions.Logging.ILogger<ApplicationDbContext>? logger = null)
        : base(path)
    {
        _logger = (Microsoft.Extensions.Logging.ILogger?)logger
               ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<ApplicationDbContext>.Instance;
    }
    /// <summary>
    /// Initializes the database asynchronously by creating the necessary tables if they don't exist.
    /// </summary>
    public async Task InitDBAsync()
    {
        // Each table is created on its own, so a failure in one does not prevent the others.
        // Create the Projects table for storing project metadata
        await CreateTableLoggedAsync<Project>();
        // Create the ProjectFiles table for storing file records per project
        await CreateTableLoggedAsync<ProjectFile>();
        // Create the AppSettings table for key-value application settings
        await CreateTableLoggedAsync<AppSettings>();
        // Simulation snapshots — one row per captured run so the Runs
        // dock tab can list + replay past executions.
        await CreateTableLoggedAsync<SimulationSnapshot>();
        // Practice attempts — one row per Submit click. Holds the code
        // snapshot, verdict, and timing telemetry so the export feature
        // can build a per-user activity log.
        await CreateTableLoggedAsync<PracticeAttempt>();
        // Per-test result rows linked to a PracticeAttempt by AttemptId.
        // Keeps first-mismatch detail so the verdict UI can re-render
        // without re-running the simulation.
        await CreateTableLoggedAsync<PracticeAttemptTestResult>();
        // Aggregate progress — one row per exercise. Powers the catalog
        // status chips and the nav-bar "n / N solved" badge.
        await CreateTableLoggedAsync<PracticeProgress>();
        // Practice hint reveals — one row per tiered hint level the student
        // revealed, so we can tell they required help and surface it in the
        // session export.
        await CreateTableLoggedAsync<PracticeHintReveal>();
        // User-authored samples — projects promoted to reusable gallery
        // entries via "import as sample". Stored here (writable) alongside
        // the built-in examples baked into the app.
        await CreateTableLoggedAsync<UserSample>();
        // Version control — per-project GitHub repo link (remote coords +
        // last-synced head + auto-commit flag).
        await CreateTableLoggedAsync<Models.VersionControl.VcProjectLink>();
        // Version control — last-synced snapshot (one row per file) so
        // status/diff work offline and push skips unchanged blobs.
        await CreateTableLoggedAsync<Models.VersionControl.VcSnapshotFile>();
    }

    /// <summary>
    /// Creates the table of <typeparamref name="T"/> if it does not exist; a failure is logged as an
    /// error with the table and the exception (the app then runs without that table: its feature
    /// reports its own failures), and the other tables are still created.
    /// </summary>
    private async Task CreateTableLoggedAsync<T>() where T : new()
    {
        try { await CreateTableAsync<T>(); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DB] the table {Table} could not be created: {Reason}", typeof(T).Name, ex.Message);
        }
    }

    /// <summary>
    /// Gets the queryable collection of projects.
    /// </summary>
    public AsyncTableQuery<Project> Projects => Table<Project>();
    /// <summary>
    /// Gets the queryable collection of captured simulation runs.
    /// </summary>
    public AsyncTableQuery<SimulationSnapshot> SimulationSnapshots => Table<SimulationSnapshot>();
    /// <summary>
    /// Gets the queryable collection of project files.
    /// </summary>
    public AsyncTableQuery<ProjectFile> ProjectFiles => Table<ProjectFile>();
    /// <summary>
    /// Gets the queryable collection of application settings.
    /// </summary>
    public AsyncTableQuery<AppSettings> Settings => Table<AppSettings>();
    /// <summary>Gets the queryable collection of Practice submissions (one row per Submit click).</summary>
    public AsyncTableQuery<PracticeAttempt> PracticeAttempts => Table<PracticeAttempt>();
    /// <summary>Gets the queryable collection of per-test results inside Practice attempts.</summary>
    public AsyncTableQuery<PracticeAttemptTestResult> PracticeAttemptTestResults => Table<PracticeAttemptTestResult>();
    /// <summary>Gets the aggregate progress per exercise (status + counters).</summary>
    public AsyncTableQuery<PracticeProgress> PracticeProgress => Table<PracticeProgress>();
    /// <summary>Gets the tiered-hint reveal log (one row per level revealed per exercise).</summary>
    public AsyncTableQuery<PracticeHintReveal> PracticeHintReveals => Table<PracticeHintReveal>();
    /// <summary>Gets the user-authored samples (imported projects promoted to gallery entries).</summary>
    public AsyncTableQuery<UserSample> UserSamples => Table<UserSample>();
    /// <summary>Gets the per-project version-control repo links.</summary>
    public AsyncTableQuery<Models.VersionControl.VcProjectLink> VcProjectLinks => Table<Models.VersionControl.VcProjectLink>();
    /// <summary>Gets the per-project last-synced snapshot files (VC mirror).</summary>
    public AsyncTableQuery<Models.VersionControl.VcSnapshotFile> VcSnapshotFiles => Table<Models.VersionControl.VcSnapshotFile>();

    #region Settings Helper Methods

    /// <summary>
    /// Gets a setting value by key.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting value or null if not found.</returns>
    public async Task<string?> GetSettingAsync(string key)
    {
        try
        {
            var setting = await Settings.Where(s => s.Key == key).FirstOrDefaultAsync();
            return setting?.Value;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DB] the setting {Key} could not be read: {Reason}", key, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Sets a setting value by key.
    /// Fires StaticOnValueChanged event after successful save.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The setting value.</param>
    public async Task SetSettingAsync(string key, string value)
    {
        try
        {
            // Upsert: update existing setting or insert a new one
            var existing = await Settings.Where(s => s.Key == key).FirstOrDefaultAsync();
            if (existing != null)
            {
                // Update the existing record with new value and timestamp
                existing.Value = value;
                existing.LastModified = DateTime.UtcNow;
                await UpdateAsync(existing);
            }
            else
            {
                // Insert a new setting record
                await InsertAsync(new AppSettings
                {
                    Key = key,
                    Value = value,
                    LastModified = DateTime.UtcNow
                });
            }
            // Notify subscribers that a setting has changed (triggers reactive updates like language switching)
            StaticOnValueChanged?.Invoke(key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DB] the setting {Key} could not be saved: {Reason}", key, ex.Message);
        }
    }

    /// <summary>
    /// Removes a setting row entirely. Used when the user clears a project's
    /// entry-point marker — leaving an empty-string row would still satisfy
    /// "key exists" lookups elsewhere, so we delete instead of overwriting.
    /// Fires <see cref="StaticOnValueChanged"/> so reactive UI re-evaluates.
    /// </summary>
    public async Task DeleteSettingAsync(string key)
    {
        try
        {
            var existing = await Settings.Where(s => s.Key == key).FirstOrDefaultAsync();
            if (existing == null) return;
            await DeleteAsync(existing);
            StaticOnValueChanged?.Invoke(key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DB] the setting {Key} could not be deleted: {Reason}", key, ex.Message);
        }
    }

    #endregion

    #region Project Entry Point

    /// <summary>
    /// Settings key prefix for the per-project entry-point marker. The full
    /// key is <c>KMILA_PROJECT_MAIN_FILE_{projectId}</c>; the value is the
    /// chosen file's <c>FileName</c> (project-scoped unique). Stored as a
    /// settings row instead of a column on <c>Project</c> to avoid a schema
    /// migration — the trade-off is one extra query per build / tab switch
    /// in the editor, which is negligible.
    /// </summary>
    /// <summary>Every per-project setting is <c>KMILA_PROJECT_&lt;what&gt;_&lt;projectId&gt;</c> (removed with its project).</summary>
    private const string ProjectKeyPrefix = "KMILA_PROJECT_";
    private const string MAIN_FILE_KEY_PREFIX = ProjectKeyPrefix + "MAIN_FILE_";

    private static string MainFileKey(int projectId) => $"{MAIN_FILE_KEY_PREFIX}{projectId}";

    /// <summary>
    /// Reads the file marked as the project's entry point. Returns null when
    /// no explicit marker has been set — callers fall back to the active
    /// editor tab in that case.
    /// </summary>
    public async Task<string?> GetProjectMainFileAsync(int projectId)
    {
        if (projectId <= 0) return null;
        var name = await GetSettingAsync(MainFileKey(projectId));
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    /// <summary>Persists <paramref name="fileName"/> as the project's entry
    /// point. Overwrites any prior selection.</summary>
    public Task SetProjectMainFileAsync(int projectId, string fileName)
        => SetSettingAsync(MainFileKey(projectId), fileName);

    /// <summary>Clears the project's entry-point marker. Build then falls
    /// back to the active editor tab.</summary>
    public Task ClearProjectMainFileAsync(int projectId)
        => DeleteSettingAsync(MainFileKey(projectId));

    #endregion

    #region Project Testbench

    /// <summary>
    /// Settings key prefix for the per-project testbench entry point used by
    /// Workbench mode. The full key is
    /// <c>KMILA_PROJECT_TESTBENCH_{projectId}</c>; the value is the chosen
    /// testbench file's project-relative path (<see cref="ProjectFile.RelativePath"/>).
    /// Mirrors the entry-point marker so no schema migration is needed. The
    /// port-moment stimulus path never reads this — it only drives the
    /// (separate) VHDL-testbench run path.
    /// </summary>
    private const string TESTBENCH_KEY_PREFIX = ProjectKeyPrefix + "TESTBENCH_";

    private static string TestbenchKey(int projectId) => $"{TESTBENCH_KEY_PREFIX}{projectId}";

    /// <summary>Reads the file chosen as the project's testbench for Workbench
    /// mode. Null when none is set.</summary>
    public async Task<string?> GetProjectTestbenchAsync(int projectId)
    {
        if (projectId <= 0) return null;
        var path = await GetSettingAsync(TestbenchKey(projectId));
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    /// <summary>Persists <paramref name="relativePath"/> as the project's
    /// testbench entry point. Overwrites any prior selection.</summary>
    public Task SetProjectTestbenchAsync(int projectId, string relativePath)
        => SetSettingAsync(TestbenchKey(projectId), relativePath);

    /// <summary>Clears the project's testbench marker.</summary>
    public Task ClearProjectTestbenchAsync(int projectId)
        => DeleteSettingAsync(TestbenchKey(projectId));

    #endregion

    #region Project Run Target

    /// <summary>
    /// Settings key prefix for the per-project Run-target mode. The full key is
    /// <c>KMILA_PROJECT_RUN_TARGET_MODE_{projectId}</c>; the value is a
    /// <see cref="RunTargetMode"/> token ("entry" / "active"). Controls whether
    /// <strong>Run</strong> simulates the designated entry point or the active
    /// editor tab. Build always validates the active tab regardless. Stored as a
    /// settings row (mirrors the entry-point marker) so no schema migration is
    /// needed. Default when unset is <see cref="RunTargetMode.EntryPoint"/>.
    /// </summary>
    private const string RUN_TARGET_MODE_KEY_PREFIX = ProjectKeyPrefix + "RUN_TARGET_MODE_";

    private static string RunTargetModeKey(int projectId) => $"{RUN_TARGET_MODE_KEY_PREFIX}{projectId}";

    /// <summary>
    /// Deletes <paramref name="project"/>'s row and every row keyed by its id — its files (<see cref="ProjectFile"/>), saved
    /// runs (<see cref="SimulationSnapshot"/>), version-control link and snapshot files, and its per-project settings (every
    /// <c>KMILA_PROJECT_&lt;what&gt;_&lt;id&gt;</c> key: main file, testbench, run target, and any added later) — in one transaction: all go, or none (v3.2.8 B; before, only the
    /// <see cref="Project"/> row went and the rest stayed orphaned). Rows only: the schema is not touched (rule 36).
    /// The project's folder is the caller's (<c>Projects.RemoveAsync</c>).
    /// </summary>
    /// <returns>How many rows of each kind were deleted, for the log.</returns>
    public async Task<string> DeleteProjectAsync(Project project)
    {
        int id = project.Id;
        string suffix = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"_{id}");
        List<string> keys = [];
        string summary = "";
        await RunInTransactionAsync(db =>
        {
            int files = db.Table<ProjectFile>().Delete(f => f.ProjectId == id);
            int runs = db.Table<SimulationSnapshot>().Delete(s => s.ProjectId == id);
            int links = db.Table<Models.VersionControl.VcProjectLink>().Delete(l => l.ProjectId == id);
            int vcFiles = db.Table<Models.VersionControl.VcSnapshotFile>().Delete(f => f.ProjectId == id);
            // The per-project keys by their convention, matched here (the settings table is small; a LIKE would read '_' as a wildcard).
            keys = db.Table<AppSettings>().ToList().Select(s => s.Key)
                .Where(k => k.StartsWith(ProjectKeyPrefix, StringComparison.Ordinal) && k.EndsWith(suffix, StringComparison.Ordinal)
                    && k.Length > ProjectKeyPrefix.Length + suffix.Length)
                .ToList();
            int settings = keys.Sum(k => db.Table<AppSettings>().Delete(s => s.Key == k));
            int rows = db.Delete(project);
            summary = $"project {id}: {rows} project row, {files} files, {runs} saved runs, {links} version-control links, {vcFiles} version-control files, {settings} settings";
        }).ConfigureAwait(false);
        foreach (var key in keys) StaticOnValueChanged?.Invoke(key);
        return summary;
    }

    /// <summary>Reads the project's Run-target mode, defaulting to
    /// <see cref="RunTargetMode.EntryPoint"/> when unset.</summary>
    public async Task<RunTargetMode> GetProjectRunTargetModeAsync(int projectId)
    {
        if (projectId <= 0) return RunTargetMode.EntryPoint;
        var token = await GetSettingAsync(RunTargetModeKey(projectId));
        return RunTargetModeExtensions.ParseToken(token);
    }

    /// <summary>Persists the project's Run-target mode.</summary>
    public Task SetProjectRunTargetModeAsync(int projectId, RunTargetMode mode)
        => SetSettingAsync(RunTargetModeKey(projectId), mode.ToToken());

    /// <summary>Clears the project's Run-target mode (reverts to the default).</summary>
    public Task ClearProjectRunTargetModeAsync(int projectId)
        => DeleteSettingAsync(RunTargetModeKey(projectId));

    #endregion
}