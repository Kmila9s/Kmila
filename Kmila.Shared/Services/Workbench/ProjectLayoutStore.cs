using Kmila.Shared.Models;
using Kmila.Shared.Repositories;

namespace Kmila.Shared.Services.Workbench;

/// <summary>
/// What a project's own arrangement file held (UI2-A7): nothing (<see cref="None"/>), an arrangement,
/// or why the file could not be used.
/// </summary>
public sealed record ProjectLayoutRead(WorkbenchLayout? Layout, WorkbenchLayoutProblem? Problem)
{
    /// <summary>The project has no arrangement of its own.</summary>
    public static readonly ProjectLayoutRead None = new(null, null);

    /// <summary>The project has the file (read or not).</summary>
    public bool Exists => Layout is not null || Problem is not null;
}

/// <summary>
/// A project's own workbench arrangement (UI2-A7): <c>.kmila-layout.json</c> at the project's root.
/// It is a project file like any other (<see cref="ProjectFiles"/>), so it shows in the file tree,
/// can be opened and edited, and travels in the <c>.kmila</c> package with the rest.
/// </summary>
public sealed class ProjectLayoutStore(ProjectFiles files, WorkbenchPanelRegistry registry)
{
    /// <summary>The file's name, at the project's root.</summary>
    public const string FileName = ".kmila-layout.json";

    /// <summary>Reads the project's arrangement: none, the arrangement, or why it cannot be used (line and position for broken JSON).</summary>
    public async Task<ProjectLayoutRead> ReadAsync(Project project)
    {
        var file = await files.FindRootFileAsync(project, FileName);
        if (file is null) return ProjectLayoutRead.None;
        var content = (await files.ReadFileContentAsync(file, project)).Content ?? string.Empty;
        var (layout, problem) = WorkbenchLayoutJson.Read(content, registry);
        return new(layout, problem);
    }

    /// <summary>Writes <paramref name="layout"/> as the project's arrangement (creating the file the first time); null when written, otherwise why not.</summary>
    public async Task<string?> WriteAsync(Project project, WorkbenchLayout layout) =>
        (await files.WriteFileAsync(project, await files.FindRootFileAsync(project, FileName), FileName, WorkbenchLayoutJson.Write(layout))).Error;

    /// <summary>Removes the project's arrangement (it goes back to the global one); null when removed or there was none, otherwise why not.</summary>
    public async Task<string?> RemoveAsync(Project project)
    {
        var file = await files.FindRootFileAsync(project, FileName);
        if (file is null) return null;
        file.Project = project;
        return await files.RemoveAsync(file) ? null : files.LastError;
    }
}
