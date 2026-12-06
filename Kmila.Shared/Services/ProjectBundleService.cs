using System.Text.Json;
using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services;

/// <summary>
/// Single-file export / import for a whole Kmila project — metadata, files,
/// saved configurations, recent snapshots. JSON format so it's diffable,
/// emailable, and easy to inspect without special tools.
/// </summary>
public class ProjectBundleService
{
    /// <summary>
    /// Bundle schema revision. Bumped on breaking changes.
    /// v2 adds <see cref="FileRecord.DirectoryPath"/> so a project's folder
    /// structure survives an export/import round-trip. v1 bundles (no
    /// DirectoryPath) still import — the field defaults to root.
    /// </summary>
    public const int SchemaVersion = 2;

    /// <summary>
    /// Largest package that import reads (256 MB), and so the size export warns about: recorded runs
    /// keep whole waveforms, and a long counter run already makes a package of ~70 MB.
    /// </summary>
    public const long MaxPackageBytes = 256L * 1024 * 1024;

    private readonly ApplicationDbContext _db;
    private readonly Projects _projects;
    private readonly ProjectFiles _files;
    private readonly ConfigurationService _configs;
    private readonly SimulationSnapshotStore _snapshots;
    private readonly ILogger _logger;

    /// <summary>Creates a new <see cref="ProjectBundleService"/>.</summary>
    /// <param name="db">Application database context.</param>
    /// <param name="projects">Project repository.</param>
    /// <param name="files">Project files repository.</param>
    /// <param name="configs">Configuration service used to resolve saved configurations.</param>
    /// <param name="snapshots">Store of simulation snapshots.</param>
    /// <param name="logger">Optional logger; a null logger is used when omitted.</param>
    public ProjectBundleService(
        ApplicationDbContext db,
        Projects projects,
        ProjectFiles files,
        ConfigurationService configs,
        SimulationSnapshotStore snapshots,
        ILogger<ProjectBundleService>? logger = null)
    {
        _db = db;
        _projects = projects;
        _files = files;
        _configs = configs;
        _snapshots = snapshots;
        _logger = (ILogger?)logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
    }

    /// <summary>
    /// Builds an in-memory bundle for <paramref name="project"/> and returns
    /// it as JSON text. Never touches the filesystem — callers pipe the
    /// result through the JS download helper or save to wherever they like.
    /// </summary>
    public async Task<string> ExportAsync(Project project)
    {
        var files = await _files.GetProjectFilesAsync(project);
        var snaps = await _snapshots.ListForProjectAsync(project.Id);
        // Configurations are global (not project-scoped) and Kmila is a
        // single-user app, so we bundle every saved configuration to keep the
        // export self-contained — the importing install gets the same configs
        // the design was built against. (There is no project→config link to
        // filter on; if per-project configs are ever added, filter here.)
        var allConfigNames = await _configs.GetConfigurationNamesAsync();
        var configs = new List<KmilaConfiguration>();
        foreach (var name in allConfigNames ?? new List<string>())
        {
            var cfg = await _configs.LoadConfigurationAsync(name);
            if (cfg != null) configs.Add(cfg);
        }

        var bundle = new Bundle
        {
            SchemaVersion = SchemaVersion,
            ExportedAt = DateTime.UtcNow,
            Project = new ProjectRecord
            {
                Name = project.Name,
                Description = project.Description,
                CreationTime = project.CreationTime
            },
            Files = files.Select(f => new FileRecord
            {
                FileName = f.FileName,
                DirectoryPath = f.DirectoryPath,
                Content = f.Content
            }).ToList(),
            Configurations = configs,
            Snapshots = snaps.Select(s => new SnapshotRecord
            {
                Label = s.Label,
                CreatedAt = s.CreatedAt,
                Time = s.Time,
                Scale = s.Scale,
                FpgaModel = s.FpgaModel,
                SignalCount = s.SignalCount,
                SampleCount = s.SampleCount,
                Pinned = s.Pinned,
                WaveformJson = s.WaveformJson
            }).ToList()
        };

        return JsonSerializer.Serialize(bundle,
            new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Parses a JSON bundle and creates a fresh project with its files,
    /// configs and snapshots. Never overwrites an existing project with the
    /// same name — appends "(imported)" / "(imported N)" instead. The result
    /// carries the new project, or why there is none (rule 25): a file that is
    /// not JSON (with its line and position), JSON without a project, or a
    /// project the database refused. Files that could not be written are listed.
    /// </summary>
    public async Task<BundleImportResult> ImportAsync(string json, string basePath)
    {
        var (bundle, problem) = Parse(json);
        if (bundle?.Project == null)
        {
            _logger.LogWarning("[ProjectBundle] Not a Kmila package: {Failure} at line {Line}, position {Position}: {Detail}",
                problem!.Failure, problem.Line, problem.Position, problem.Detail);
            return problem;
        }

        try
        {
            // Resolve a unique name
            var existingNames = (await _projects.GetListAsync() ?? new())
                .Select(p => p.Name.ToLowerInvariant())
                .ToHashSet();
            string name = bundle.Project.Name + " (imported)";
            for (int i = 2; existingNames.Contains(name.ToLowerInvariant()); i++)
                name = $"{bundle.Project.Name} (imported {i})";

            var folder = SanitizeFolder($"Import_{name}_{DateTime.UtcNow.Ticks}");
            var project = new Project
            {
                Name = name,
                Description = bundle.Project.Description ?? string.Empty,
                BasePath = Path.Combine(basePath, "Projects", folder)
            };

            if (!await _projects.CreateAsync(project))
                return BundleImportResult.Failed(BundleImportFailure.ProjectNotCreated, _projects.LastError);

            var skipped = new List<string>();
            foreach (var fileRec in bundle.Files ?? new())
            {
                if (string.IsNullOrWhiteSpace(fileRec.FileName)) continue;
                var created = await _files.CreateAsync(new ProjectFile
                {
                    Project = project,
                    FileName = fileRec.FileName,
                    DirectoryPath = fileRec.DirectoryPath ?? string.Empty,
                    Content = fileRec.Content ?? string.Empty
                });
                if (!created)
                {
                    var where = string.IsNullOrEmpty(fileRec.DirectoryPath) ? fileRec.FileName : $"{fileRec.DirectoryPath}/{fileRec.FileName}";
                    skipped.Add($"{where}: {_files.LastError}");
                    _logger.LogWarning("[ProjectBundle] {Project}: file {File} was not imported: {Reason}", name, where, _files.LastError);
                }
            }

            foreach (var cfg in bundle.Configurations ?? new())
            {
                if (cfg == null || string.IsNullOrWhiteSpace(cfg.Name)) continue;
                await _configs.SaveConfigurationAsync(cfg);
            }

            foreach (var sr in bundle.Snapshots ?? new())
            {
                var wd = WaveformData.FromJson(sr.WaveformJson);
                if (wd == null)
                {
                    _logger.LogWarning("[ProjectBundle] {Project}: run \"{Label}\" skipped, its waveform is not readable", name, sr.Label);
                    continue;
                }
                await _snapshots.CaptureAsync(
                    project.Id, wd, sr.Time, sr.Scale, sr.FpgaModel,
                    label: sr.Label);
            }

            return new BundleImportResult(project, BundleImportFailure.None, null, 0, 0, skipped);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ProjectBundle] Import of \"{Name}\" failed", bundle.Project.Name);
            return BundleImportResult.Failed(BundleImportFailure.Error, ex.Message);
        }
    }

    /// <summary>
    /// Reads the package's project name without importing anything, so the import dialog can
    /// suggest it. When the file is not a Kmila package, the result says why (as
    /// <see cref="ImportAsync"/> would) and the name is null.
    /// </summary>
    public static (string? Name, BundleImportResult? Problem) Peek(string json)
    {
        var (bundle, problem) = Parse(json);
        return (bundle?.Project?.Name, problem);
    }

    /// <summary>
    /// The parser's reason without its own «| LineNumber: n | BytePositionInLine: m» tail, which
    /// counts from 0 and would contradict the line and position shown (counted from 1).
    /// </summary>
    private static string ParserReason(string message)
    {
        var tail = message.IndexOf(" | LineNumber:", StringComparison.Ordinal);
        return (tail > 0 ? message[..tail] : message).TrimEnd('.', ' ');
    }

    /// <summary>The one parser of a package: the bundle with its project, or the reason there is none.</summary>
    private static (Bundle? Bundle, BundleImportResult? Problem) Parse(string json)
    {
        Bundle? bundle;
        try
        {
            bundle = JsonSerializer.Deserialize<Bundle>(json);
        }
        catch (JsonException ex)
        {
            // JsonException counts lines and bytes from 0; people count from 1.
            var line = (ex.LineNumber ?? 0) + 1;
            var position = (ex.BytePositionInLine ?? 0) + 1;
            return (null, BundleImportResult.Failed(BundleImportFailure.NotJson, ParserReason(ex.Message), line, position));
        }
        if (bundle?.Project == null || string.IsNullOrWhiteSpace(bundle.Project.Name))
            return (null, BundleImportResult.Failed(BundleImportFailure.NoProject));
        return (bundle, null);
    }

    private static string SanitizeFolder(string s)
    {
        var buf = new System.Text.StringBuilder();
        foreach (var c in s)
            buf.Append(char.IsLetterOrDigit(c) ? c : '_');
        return buf.ToString();
    }

    // ---- DTOs ----

    /// <summary>Why <see cref="ImportAsync"/> created no project.</summary>
    public enum BundleImportFailure
    {
        /// <summary>The project was created.</summary>
        None,
        /// <summary>The file is not JSON; <see cref="BundleImportResult.Line"/> and <see cref="BundleImportResult.Position"/> say where it breaks.</summary>
        NotJson,
        /// <summary>The JSON has no <c>Project</c> block with a <c>Name</c>: it is not a Kmila package.</summary>
        NoProject,
        /// <summary>The database refused the new project; the detail is its reason.</summary>
        ProjectNotCreated,
        /// <summary>Something else failed while writing the project; the detail is the exception's message (the trace is in the log).</summary>
        Error
    }

    /// <summary>
    /// Outcome of <see cref="ImportAsync"/>: the new project, or the failure with its detail.
    /// </summary>
    /// <param name="Project">The new project; null when the import failed.</param>
    /// <param name="Failure">Why there is no project, or <see cref="BundleImportFailure.None"/>.</param>
    /// <param name="Detail">The reason given by the parser, the database or the exception.</param>
    /// <param name="Line">For <see cref="BundleImportFailure.NotJson"/>: the line where the JSON breaks, from 1.</param>
    /// <param name="Position">For <see cref="BundleImportFailure.NotJson"/>: the position in that line, from 1.</param>
    /// <param name="SkippedFiles">Files of an imported project that could not be written, each with its reason.</param>
    public sealed record BundleImportResult(Project? Project, BundleImportFailure Failure, string? Detail,
        long Line, long Position, IReadOnlyList<string> SkippedFiles)
    {
        internal static BundleImportResult Failed(BundleImportFailure failure, string? detail = null, long line = 0, long position = 0) =>
            new(null, failure, detail, line, position, Array.Empty<string>());

        /// <summary>
        /// The failure in the person's words (rule 25): what is wrong with the file, where, and what to
        /// do. Empty when the project was created.
        /// </summary>
        public string Describe(Traductor t) => Failure switch
        {
            BundleImportFailure.None => string.Empty,
            BundleImportFailure.NotJson => t.T("BUNDLE_ERR_NOT_JSON_FMT", Line, Position, Detail ?? string.Empty),
            BundleImportFailure.NoProject => t.T("BUNDLE_ERR_NO_PROJECT"),
            BundleImportFailure.ProjectNotCreated => t.T("BUNDLE_ERR_NOT_CREATED_FMT", Detail ?? string.Empty),
            _ => t.T("BUNDLE_ERR_FAILED_FMT", Detail ?? string.Empty),
        };
    }

    /// <summary>Top-level bundle JSON shape.</summary>
    public class Bundle
    {
        /// <summary>Schema revision of this bundle.</summary>
        public int SchemaVersion { get; set; }
        /// <summary>UTC timestamp when the bundle was exported.</summary>
        public DateTime ExportedAt { get; set; }
        /// <summary>Project metadata.</summary>
        public ProjectRecord? Project { get; set; }
        /// <summary>Source files contained in the project.</summary>
        public List<FileRecord> Files { get; set; } = new();
        /// <summary>Saved configurations associated with the project.</summary>
        public List<KmilaConfiguration> Configurations { get; set; } = new();
        /// <summary>Simulation snapshots included in the bundle.</summary>
        public List<SnapshotRecord> Snapshots { get; set; } = new();
    }

    /// <summary>Minimal project metadata embedded in the bundle (name, description, creation timestamp).</summary>
    public class ProjectRecord
    {
        /// <summary>Project name.</summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>Optional project description.</summary>
        public string? Description { get; set; }
        /// <summary>Timestamp when the project was originally created.</summary>
        public DateTime CreationTime { get; set; }
    }

    /// <summary>One source file inside the bundle: filename, sub-directory (v2+), plus full text content.</summary>
    public class FileRecord
    {
        /// <summary>File name (without directory).</summary>
        public string FileName { get; set; } = string.Empty;
        /// <summary>
        /// Project-relative sub-directory (forward slashes), added in schema v2.
        /// Absent in v1 bundles — deserializes to null, treated as project root.
        /// </summary>
        public string? DirectoryPath { get; set; }
        /// <summary>Full text content of the file.</summary>
        public string? Content { get; set; }
    }

    /// <summary>One simulation snapshot included in the bundle (label, scale, FPGA target, signal/sample counts, pinned flag).</summary>
    public class SnapshotRecord
    {
        /// <summary>Display label for the snapshot.</summary>
        public string Label { get; set; } = string.Empty;
        /// <summary>UTC timestamp when the snapshot was captured.</summary>
        public DateTime CreatedAt { get; set; }
        /// <summary>Simulated time at which the snapshot was taken, in <see cref="Scale"/> units.</summary>
        public int Time { get; set; }
        /// <summary>Time scale unit for <see cref="Time"/>.</summary>
        public string Scale { get; set; } = "US";
        /// <summary>Target FPGA model, if any.</summary>
        public string? FpgaModel { get; set; }
        /// <summary>Number of signals in the captured waveform.</summary>
        public int SignalCount { get; set; }
        /// <summary>Number of samples in the captured waveform.</summary>
        public int SampleCount { get; set; }
        /// <summary>Whether the snapshot is pinned.</summary>
        public bool Pinned { get; set; }
        /// <summary>Serialized waveform data as JSON.</summary>
        public string WaveformJson { get; set; } = string.Empty;
    }
}
