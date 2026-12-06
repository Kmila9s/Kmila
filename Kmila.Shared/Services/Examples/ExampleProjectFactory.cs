using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;

namespace Kmila.Shared.Services.Examples;

/// <summary>
/// What became of «open an example»: the new project, the files that could not be written (each
/// with its reason) or, when there is no project, why.
/// </summary>
/// <param name="Project">The new project; null when it could not be created.</param>
/// <param name="Error">Why there is no project, in the person's words; null when there is one.</param>
/// <param name="SkippedFiles">«file: reason» for every file of the example that was not written.</param>
public sealed record ExampleCreation(Project? Project, string? Error, IReadOnlyList<string> SkippedFiles);

/// <summary>
/// Creates a project from a built-in example (UI1-F): its files, its pre-wired Visual canvas and
/// what it opens with (the Demo board's port moments, or the example's testbench). Inicio and
/// Proyectos both open examples through this one place; the page only shows the outcome.
/// </summary>
public sealed class ExampleProjectFactory(Projects projects, ProjectFiles files, ApplicationDbContext db,
    ConfigurationService configs, SimulationParameters sim, SelectedFPGA fpga, Traductor t)
{
    /// <summary>
    /// Creates <paramref name="example"/> as a new project under the app's data folder. A name already
    /// taken gets « (2)», « (3)»…, so opening the same example twice gives two projects.
    /// </summary>
    public async Task<ExampleCreation> CreateAsync(ExampleDef example)
    {
        var name = await FindAvailableNameAsync(t.T(example.NameKey));
        var folder = name.Replace(" ", "").Replace("·", "").Replace("/", "_").Replace("-", "_");
        var project = new Project
        {
            Name = name,
            Description = t.T(example.DescKey),
            BasePath = Path.Combine(AppDataRoot.Resolve(), "Projects", folder),
        };
        if (!await projects.CreateAsync(project))
            return new ExampleCreation(null, t.T("PROJECTS_SAMPLE_NOT_CREATED_FMT", name, projects.LastError), Array.Empty<string>());

        var skipped = new List<string>();
        async Task WriteAsync(string fileName, string content)
        {
            if (!await files.CreateAsync(new ProjectFile { Project = project, FileName = fileName, Content = content }))
                skipped.Add($"{fileName}: {files.LastError}");
        }

        // A multi-file example (the capstone) leaves Vhd empty and brings every file in ExtraFiles.
        if (!string.IsNullOrEmpty(example.Vhd)) await WriteAsync(example.MainFileName, example.Vhd);
        if (example.ExtraFiles is not null)
            foreach (var (fileName, content) in example.ExtraFiles())
                await WriteAsync(fileName, content);
        // The canvas takes the main design's stem, the name the Visual tab looks for.
        await WriteAsync(Path.GetFileNameWithoutExtension(example.MainFileName) + ".kviz", example.Kviz);

        if (example.Id == "demo")
        {
            // SaveConfigurationAsync records a failed save in LastError and the trace; the project stands without it.
            await configs.SaveConfigurationAsync(DemoConfiguration());
            sim.PendingConfigurationName = t.T("PROJECTS_SAMPLE_CONFIG_NAME");
        }
        else if (!string.IsNullOrEmpty(example.TestbenchFile))
        {
            // Settings reads and writes log their own failure and never throw (ApplicationDbContext).
            await db.SetProjectTestbenchAsync(project.Id, example.TestbenchFile);
        }
        return new ExampleCreation(project, null, skipped);
    }

    /// <summary>
    /// Suffixes « (N)» onto the name until no project has it (case-insensitive, as the repository
    /// compares names).
    /// </summary>
    private async Task<string> FindAvailableNameAsync(string baseName)
    {
        var existing = (await projects.GetListAsync() ?? new())
            .Select(p => p.Name.ToLowerInvariant()).ToHashSet();
        if (!existing.Contains(baseName.ToLowerInvariant())) return baseName;
        for (var i = 2; i < 1000; i++)
        {
            var candidate = $"{baseName} ({i})";
            if (!existing.Contains(candidate.ToLowerInvariant())) return candidate;
        }
        return $"{baseName} ({DateTime.Now:yyyyMMdd_HHmmss})";
    }

    /// <summary>
    /// The Demo board's ready-to-run configuration (its 5 inputs), 30 µs on the chosen FPGA:
    /// clk is the clock; reset pulses 0–50 ns; run starts at 100 ns and pauses from 12 µs to 18 µs so
    /// every output can be seen to freeze and resume; dir stays '1'; nudge pulses once at 22 µs.
    /// </summary>
    private KmilaConfiguration DemoConfiguration()
    {
        static PortMomentConfiguration Port(string name, params (int Time, string Scale, string Value)[] values) => new()
        {
            PortName = name,
            Values = values.Select(v => new PortMomentValue { Time = v.Time, TimeScale = v.Scale, Value = v.Value }).ToList(),
        };
        var moments = new List<PortMomentConfiguration>
        {
            Port("clk", (0, "CLK", "CLOCK")),
            Port("reset", (0, "NS", "1"), (50, "NS", "0")),
            Port("run", (0, "NS", "0"), (100, "NS", "1"), (12000, "NS", "0"), (18000, "NS", "1")),
            Port("dir", (0, "NS", "1")),
            Port("nudge", (0, "NS", "0"), (22000, "NS", "1"), (23000, "NS", "0")),
        };
        return ConfigurationService.CreateConfiguration(
            name: t.T("PROJECTS_SAMPLE_CONFIG_NAME"),
            description: t.T("PROJECTS_SAMPLE_CONFIG_DESCRIPTION"),
            fpga: fpga?.FPGA,
            fpgaPath: fpga?.Path ?? string.Empty,
            timeValue: 30,
            timeScale: "US",
            portMoments: moments);
    }
}
