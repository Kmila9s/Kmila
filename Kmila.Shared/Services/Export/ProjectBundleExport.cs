using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Export;

/// <summary>
/// «Export project»: the whole project as one <c>.kmila</c> package (files, configurations, recent
/// runs), downloaded in the browser or saved under Documents/Kmila/Projects in the apps. Settings
/// and the editor's ⋯ menu call this same action.
/// </summary>
public sealed class ProjectBundleExport(ProjectBundleService bundles, IFileExportService export,
    KmilaToastService toast, Traductor t)
{
    /// <summary>Exports <paramref name="project"/> and tells the person where it went, or why it failed.</summary>
    public async Task ExportAsync(Project project)
    {
        try
        {
            var json = await bundles.ExportAsync(project);
            var result = await export.SaveTextAsync(ExportCategory.Projects,
                ExportFileName.Safe(project.Name, "project") + ".kmila", "application/json", json);
            toast.Exported(t, result, t.T("BUNDLE_EXPORTED_FMT", project.Name));
        }
        catch (Exception ex)
        {
            toast.Failure(t.T("COMMON_EXPORT_FAILED"), ex, project.Name);
        }
    }

}
