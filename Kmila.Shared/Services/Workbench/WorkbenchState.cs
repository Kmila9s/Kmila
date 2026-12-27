using Kmila.Shared.Models;
using Kmila.Shared.Services.Ui;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Workbench;

/// <summary>Who an arrangement is saved for (UI2-A7): every project, or only the one open.</summary>
public enum WbSaveScope
{
    /// <summary>The global arrangement, on this device: every project without one of its own uses it.</summary>
    AllProjects,
    /// <summary>The project's own arrangement (<see cref="ProjectLayoutStore.FileName"/>): it travels with the project.</summary>
    ThisProject,
}

/// <summary>A saved arrangement that could not be used (rule 25): which one, and why.</summary>
/// <param name="InProject">The project's own file (else the global one on this device).</param>
/// <param name="Problem">Why, with the line and position for broken JSON.</param>
public sealed record WorkbenchLoadIssue(bool InProject, WorkbenchLayoutProblem Problem);

/// <summary>What failed while saving (UI2-A7), for the dialog to say which step, on what and why.</summary>
public enum WbSaveStep
{
    /// <summary>Storing the global arrangement on this device.</summary>
    WriteGlobal,
    /// <summary>Writing the project's own file.</summary>
    WriteProjectFile,
    /// <summary>Removing the project's own file (going back to the global one).</summary>
    RemoveProjectFile,
}

/// <summary>Why saving did not complete: the step and, for a project file, the repository's reason (the device's storage gives none: SafeJs logged it).</summary>
public sealed record WbSaveFailure(WbSaveStep Step, string? Reason = null);

/// <summary>
/// The editor workbench's state in Advanced (UI2-A): the saved arrangement, the draft the user is
/// shaping (temporary until «Guardar acomodo»: opening a project goes back to what is saved),
/// and what belongs to the session only — which tab each stack shows (the panel used last) and
/// the maximized panel. Every change of the arrangement goes through <see cref="Apply"/> with an
/// operation of <see cref="WorkbenchOps"/>.
/// The saved arrangement is the open project's own (<see cref="ProjectLayoutStore"/>) when it has
/// one, else the global one on this device (UI2-A7); saving chooses which with <see cref="WbSaveScope"/>.
/// </summary>
public sealed class WorkbenchState(UserPreferences prefs, ProjectLayoutStore projectLayouts, WorkbenchPanelRegistry registry, ILogger<WorkbenchState> log)
{
    private Task? _init;
    private readonly List<string> _recent = [];
    // The global arrangement as stored on this device (or the factory one).
    private WorkbenchLayout _global = WorkbenchPresets.Create(WbPreset.Factory, registry);

    /// <summary>The panels the workbench knows.</summary>
    public WorkbenchPanelRegistry Registry => registry;

    /// <summary>The arrangement last saved and in use: the project's own, the global one, or the factory one.</summary>
    public WorkbenchLayout Saved { get; private set; } = WorkbenchPresets.Create(WbPreset.Factory, registry);

    /// <summary>The arrangement on show: the saved one, or the draft being shaped.</summary>
    public WorkbenchLayout Layout { get; private set; } = WorkbenchPresets.Create(WbPreset.Factory, registry);

    // IsDirty compares the two as JSON: remembered for the pair it was computed for (the view asks on every render).
    private (WorkbenchLayout Layout, WorkbenchLayout Saved, bool Dirty)? _dirty;

    /// <summary>The arrangement on show differs from the saved one.</summary>
    public bool IsDirty
    {
        get
        {
            if (_dirty is { } d && ReferenceEquals(d.Layout, Layout) && ReferenceEquals(d.Saved, Saved)) return d.Dirty;
            var dirty = !ReferenceEquals(Layout, Saved) && !WorkbenchLayoutJson.Same(Layout, Saved);
            _dirty = (Layout, Saved, dirty);
            return dirty;
        }
    }

    /// <summary>The project open in the editor, whose own arrangement is read and written; null before one opens.</summary>
    public Project? Project { get; private set; }

    /// <summary>The open project's name, for the texts that speak of it; empty before one opens.</summary>
    public string ProjectName => Project?.Name ?? string.Empty;

    /// <summary>Where <see cref="Saved"/> comes from: the project's own file (when it has one that could be read), or the global arrangement.</summary>
    public WbSaveScope Origin => HasProjectFile && LoadProblem?.InProject != true ? WbSaveScope.ThisProject : WbSaveScope.AllProjects;

    /// <summary>The open project has its own arrangement file, even one that could not be read.</summary>
    public bool HasProjectFile { get; private set; }

    /// <summary>The panel filling the workbench, or none.</summary>
    public string? Maximized { get; private set; }

    /// <summary>
    /// The last saved arrangement that could not be used (another one is on show instead), for the
    /// editor to tell the user once; null when everything read was used.
    /// </summary>
    public WorkbenchLoadIssue? LoadProblem { get; private set; }

    /// <summary>
    /// The workbench lays out zones (Advanced, wide enough) rather than the fixed drawers: the
    /// editor hands it the panels that only live in zones (the Visual's palette and inspector).
    /// </summary>
    public bool Zoned { get; private set; }

    /// <summary>Raised after anything here changed.</summary>
    public event Action? Changed;

    /// <summary>Raised when something asks to save the arrangement (the view's button, a shortcut): the save dialog opens and asks for whom.</summary>
    public event Action? SaveRequested;

    /// <summary>Reads the global arrangement once. Idempotent; concurrent callers wait for the same read.</summary>
    public Task InitializeAsync() => _init ??= ReadGlobalAsync();

    private async Task ReadGlobalAsync()
    {
        var json = await prefs.GetAsync(PrefKey.Workbench);
        if (!string.IsNullOrWhiteSpace(json))
        {
            var (layout, problem) = WorkbenchLayoutJson.Read(json, registry);
            if (layout is not null) _global = layout;
            else
            {
                LoadProblem = new(false, problem!);
                log.LogWarning("The saved workbench arrangement ({Key}) was not used: {Failure} at line {Line}, position {Position}: {Reason}. The factory arrangement is on show.",
                    PrefKey.Workbench.Name, problem!.Failure, problem.Line, problem.Position, problem.Reason);
            }
        }
        if (Project is null) Show(_global);
    }

    /// <summary>
    /// Opens <paramref name="project"/>'s arrangement: its own file when it has one that can be read,
    /// else the global one (a file that cannot be read is reported in <see cref="LoadProblem"/>).
    /// The draft of the project before is dropped.
    /// </summary>
    public async Task OpenProjectAsync(Project project)
    {
        await InitializeAsync();
        Project = project;
        Maximized = null;
        var read = await projectLayouts.ReadAsync(project);
        HasProjectFile = read.Exists;
        if (LoadProblem?.InProject == true) LoadProblem = null;
        if (read.Layout is not null)
        {
            Show(read.Layout);
            return;
        }
        if (read.Problem is { } problem)
        {
            LoadProblem = new(true, problem);
            log.LogWarning("The project's workbench arrangement ({File} in «{Project}») was not used: {Failure} at line {Line}, position {Position}: {Reason}. The global arrangement is on show.",
                ProjectLayoutStore.FileName, project.Name, problem.Failure, problem.Line, problem.Position, problem.Reason);
        }
        Show(_global);
    }

    /// <summary>
    /// Saves the arrangement on show for <paramref name="scope"/>. For every project it becomes the
    /// global one and this project lets go of its own file, so it uses it too; for this project it
    /// is written to the project's file. Null when saved; otherwise the step that failed and why
    /// (the draft stays on show, nothing is lost).
    /// </summary>
    public async Task<WbSaveFailure?> SaveAsync(WbSaveScope scope)
    {
        if (scope == WbSaveScope.ThisProject)
        {
            var project = Project ?? throw new InvalidOperationException("The arrangement cannot be saved for this project: no project is open in the editor.");
            if (await projectLayouts.WriteAsync(project, Layout) is { } writeError)
                return new(WbSaveStep.WriteProjectFile, writeError);
            HasProjectFile = true;
            Saved = Layout;
            ClearProblem(inProject: true);
            Changed?.Invoke();
            return null;
        }
        if (!await prefs.SetAsync(PrefKey.Workbench, WorkbenchLayoutJson.Write(Layout)))
            return new(WbSaveStep.WriteGlobal);
        _global = Layout;
        ClearProblem(inProject: false);
        return await UseGlobalAsync();
    }

    /// <summary>Asks for the arrangement to be saved (the save dialog answers).</summary>
    public void RequestSave() => SaveRequested?.Invoke();

    /// <summary>
    /// This project goes back to the global arrangement: its own file is removed and the global
    /// one is on show (saving for every project ends here too). Null when done; otherwise why the
    /// file could not be removed.
    /// </summary>
    public async Task<WbSaveFailure?> UseGlobalAsync()
    {
        if (Project is not null && HasProjectFile)
        {
            if (await projectLayouts.RemoveAsync(Project) is { } removeError)
            {
                Changed?.Invoke();
                return new(WbSaveStep.RemoveProjectFile, removeError);
            }
            HasProjectFile = false;
            ClearProblem(inProject: true);
        }
        Saved = _global;
        // Going back to the global arrangement shows it; saving for everyone already shows it.
        Layout = _global;
        Changed?.Invoke();
        return null;
    }

    private void ClearProblem(bool inProject)
    {
        if (LoadProblem?.InProject == inProject) LoadProblem = null;
    }

    private void Show(WorkbenchLayout saved)
    {
        Saved = saved;
        Layout = saved;
        Changed?.Invoke();
    }

    /// <summary>Changes the arrangement on show with <paramref name="op"/> (it stays a draft until saved).</summary>
    public void Apply(Func<WorkbenchLayout, WorkbenchLayout> op)
    {
        var next = op(Layout);
        if (ReferenceEquals(next, Layout)) return;
        Layout = next;
        if (Maximized is not null && WorkbenchOps.Locate(Layout, Maximized) is null) Maximized = null;
        Changed?.Invoke();
    }

    /// <summary>Puts a ready-made arrangement on show (a draft until saved).</summary>
    public void UsePreset(WbPreset preset) => Apply(_ => WorkbenchPresets.Create(preset, registry));

    /// <summary>Drops the draft: the saved arrangement is on show again.</summary>
    public void Revert()
    {
        Maximized = null;
        if (ReferenceEquals(Layout, Saved)) return;
        Layout = Saved;
        Changed?.Invoke();
    }

    /// <summary>Makes <paramref name="panel"/> the open tab of its stack (and of any stack it joins later).</summary>
    public void Reveal(string panel)
    {
        if (_recent.Count > 0 && _recent[0] == panel) return;
        _recent.Remove(panel);
        _recent.Insert(0, panel);
        Changed?.Invoke();
    }

    /// <summary>The open tab among <paramref name="panels"/>: the one used last, else the first.</summary>
    public string Active(IReadOnlyList<string> panels)
    {
        foreach (var p in _recent)
            if (panels.Contains(p)) return p;
        return panels[0];
    }

    /// <summary>
    /// Whether the home panel draws <paramref name="section"/> in <paramref name="view"/> (UI2-A5):
    /// the canvas shows it (with the view beside, UI2-A6) and, where the workbench lays out zones,
    /// the arrangement left it at home.
    /// Not <paramref name="arranged"/> (Simple, which stays as it comes): always.
    /// </summary>
    public bool ShowsAtHome(string section, EditorView view, bool arranged) =>
        !arranged
        || (WorkbenchOps.IsShown(Layout, view, Zoned ? WorkbenchOps.BesideOf(Layout, view) : null, section, registry)
            && (!Zoned || WorkbenchOps.IsAtHome(Layout, section, registry)));

    /// <summary>Set by the workbench when it starts or stops laying out zones.</summary>
    public void SetZoned(bool zoned)
    {
        if (zoned == Zoned) return;
        Zoned = zoned;
        Changed?.Invoke();
    }

    /// <summary>Fills the workbench with <paramref name="panel"/>, or gives the room back (null).</summary>
    public void SetMaximized(string? panel)
    {
        if (panel == Maximized) return;
        Maximized = panel;
        if (panel is not null) Reveal(panel);
        Changed?.Invoke();
    }
}
