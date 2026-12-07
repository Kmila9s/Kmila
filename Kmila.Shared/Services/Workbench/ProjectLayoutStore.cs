using Kmila.Shared.Models;
using Kmila.Shared.Repositories;

namespace Kmila.Shared.Services.Workbench;

/// <summary>
/// What a project's own arrangement file held (UI2-A7): nothing (<see cref="Exists"/> false), an
/// arrangement, or why the file could not be used.
/// </summary>
public sealed record ProjectLayoutRead(bool Exists, WorkbenchLayout? Layout, WorkbenchLayoutProblem? Problem)
{
    /// <summary>The project has no arrangement of its own.</summary>
    public static readonly ProjectLayoutRead None = new(false, null, null);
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

    /// <summary>Whether <paramref name="file"/> is the project's arrangement file.</summary>
    public static bool Is(ProjectFile file) =>
        file.FileName == FileName && ProjectFiles.NormalizeDirectoryPath(file.DirectoryPath).Length == 0;

    /// <summary>Reads the project's arrangement: none, the arrangement, or why it cannot be used (line and position for broken JSON).</summary>
    public async Task<ProjectLayoutRead> ReadAsync(Project project)
    {
        var file = await FindAsync(project);
        if (file is null) return ProjectLayoutRead.None;
        var content = (await files.ReadFileContentAsync(file, project)).Content ?? string.Empty;
        var (layout, problem) = WorkbenchLayoutJson.Read(content, registry);
        return new(true, layout, problem);
    }

    /// <summary>Writes <paramref name="layout"/> as the project's arrangement (creating the file the first time); null when written, otherwise why not.</summary>
    public async Task<string?> WriteAsync(Project project, WorkbenchLayout layout)
    {
        var json = WorkbenchLayoutJson.Write(layout);
        var file = await FindAsync(project);
        if (file is null)
        {
            var created = new ProjectFile { FileName = FileName, DirectoryPath = string.Empty, Content = json, ProjectId = project.Id, Project = project };
            return await files.CreateAsync(created) ? null : files.LastError;
        }
        file.Content = json;
        file.Project = project;
        return await files.UpdateAsync(file) ? null : files.LastError;
    }

    /// <summary>Removes the project's arrangement (it goes back to the global one); null when removed or there was none, otherwise why not.</summary>
    public async Task<string?> RemoveAsync(Project project)
    {
        var file = await FindAsync(project);
        if (file is null) return null;
        file.Project = project;
        return await files.RemoveAsync(file) ? null : files.LastError;
    }

    private async Task<ProjectFile?> FindAsync(Project project) =>
        (await files.GetProjectFilesAsync(project)).FirstOrDefault(Is);
}
