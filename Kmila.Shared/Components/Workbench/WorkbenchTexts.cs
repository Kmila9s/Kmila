using Kmila.Shared.Services;
using Kmila.Shared.Services.Workbench;

namespace Kmila.Shared.Components.Workbench;

/// <summary>
/// The one place that turns the workbench's failures into what the user reads (rule 25): where a
/// saved arrangement breaks, why it was not used, and which step of a save failed, on what file.
/// </summary>
public static class WorkbenchTexts
{
    /// <summary>Where a saved arrangement breaks: line, position and reason, or the reason alone.</summary>
    public static string Where(Traductor t, WorkbenchLayoutProblem p) =>
        p.Line > 0 ? t.T("WB_AT_FMT", p.Line, p.Position, p.Reason) : p.Reason;

    /// <summary>Why a saved arrangement (this device's or the project's file) was not used, and what to do.</summary>
    public static string LoadProblem(Traductor t, WorkbenchLoadIssue issue)
    {
        var (p, file) = (issue.Problem, ProjectLayoutStore.FileName);
        return (issue.InProject, p.Failure == WorkbenchLayoutFailure.NewerVersion) switch
        {
            (false, true) => t.T("WB_LOAD_NEWER_FMT", p.Reason),
            (false, false) => t.T("WB_LOAD_BROKEN_FMT", Where(t, p)),
            (true, true) => t.T("WB_LOAD_PROJECT_NEWER_FMT", file, p.Reason),
            (true, false) => t.T("WB_LOAD_PROJECT_BROKEN_FMT", file, Where(t, p)),
        };
    }

    /// <summary>Which step of a save failed, on what, why and what to do.</summary>
    public static string SaveFailure(Traductor t, WbSaveFailure f, string project) => f.Step switch
    {
        WbSaveStep.WriteGlobal => t.T("WB_SAVE_FAILED_GLOBAL"),
        WbSaveStep.WriteProjectFile => t.T("WB_SAVE_FAILED_PROJECT_FMT", ProjectLayoutStore.FileName, project, f.Reason ?? ""),
        _ => t.T("WB_SAVE_FAILED_REMOVE_FMT", ProjectLayoutStore.FileName, project, f.Reason ?? ""),
    };
}
