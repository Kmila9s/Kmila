using BlazorBootstrap;
using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Services.Workbench;

/// <summary>The ids of the editor's own panels. Ids are stored in layouts: never rename one.</summary>
public static class WbPanelIds
{
    /// <summary>The design tree with the files and the resources.</summary>
    public const string Design = "design";
    /// <summary>The inspector of the code, blocks and circuit views.</summary>
    public const string Inspector = "inspector";
    /// <summary>The waveforms.</summary>
    public const string Waves = "waves";
    /// <summary>The problems of the last build.</summary>
    public const string Problems = "problems";
    /// <summary>The build and run log.</summary>
    public const string Output = "output";
    /// <summary>The Visual view's widget palette.</summary>
    public const string Widgets = "widgets";
    /// <summary>The Visual view's inspector (the selected widget).</summary>
    public const string VisualInspector = "visual-inspector";

    // The sections (UI2-A5): parts of the tree and of the inspector that can leave for a panel of their own.

    /// <summary>The project's files (a section of the tree).</summary>
    public const string Files = "files";
    /// <summary>The resources the built top uses (a section of the tree).</summary>
    public const string Resources = "resources";
    /// <summary>The selected signal (a section of the inspector).</summary>
    public const string Selection = "selection";
    /// <summary>The selected problem (a section of the inspector).</summary>
    public const string Problem = "problem";
    /// <summary>The simulation's settings (a section of the inspector).</summary>
    public const string Simulation = "simulation";
    /// <summary>The stimuli (a section of the inspector).</summary>
    public const string Stimuli = "stimuli";
    /// <summary>The step-by-step settings (a section of the inspector).</summary>
    public const string Steps = "steps";
}

/// <summary>
/// A panel the workbench can place (UI2-A): its id, its title (a dictionary key), its icon,
/// the zone it starts in, the views that have it (null: every view), and for a section the
/// panel that is its home (UI2-A5). A section the arrangement does not place is drawn inside its
/// home, as part of it; placed, it is a panel of its own.
/// </summary>
public sealed record WorkbenchPanel(string Id, string TitleKey, IconName Icon, WbZone DefaultZone,
                                    IReadOnlySet<EditorView>? Views = null, string? Home = null)
{
    /// <summary>Whether <paramref name="view"/> has this panel.</summary>
    public bool In(EditorView view) => Views is null || Views.Contains(view);

    /// <summary>A section of another panel (its home), rather than a panel from the start.</summary>
    public bool IsSection => Home is not null;
}

/// <summary>
/// The panels the workbench knows, in their default order (OCP: a panel is added by registering
/// it, never by testing ids where layouts are read). Layouts drop ids it does not know and gain
/// the panels they lack (<see cref="WorkbenchOps.Normalize"/>).
/// </summary>
public sealed class WorkbenchPanelRegistry
{
    private readonly Dictionary<string, WorkbenchPanel> _byId;

    /// <summary>Registers <paramref name="panels"/>; ids must be unique.</summary>
    public WorkbenchPanelRegistry(IEnumerable<WorkbenchPanel> panels)
    {
        All = panels.ToList();
        _byId = new Dictionary<string, WorkbenchPanel>(StringComparer.Ordinal);
        foreach (var p in All)
            if (!_byId.TryAdd(p.Id, p))
                throw new ArgumentException($"The workbench panel id '{p.Id}' is registered twice; each panel needs its own id.", nameof(panels));
        foreach (var p in All.Where(p => p.IsSection))
            if (Find(p.Home!) is not { IsSection: false })
                throw new ArgumentException($"The section '{p.Id}' has '{p.Home}' as its home, but no panel (that is not itself a section) is registered with that id.", nameof(panels));
    }

    /// <summary>The panels, in their default order (each section right after its home).</summary>
    public IReadOnlyList<WorkbenchPanel> All { get; }

    /// <summary>The sections whose home is <paramref name="home"/>, in order.</summary>
    public IEnumerable<WorkbenchPanel> SectionsOf(string home) => All.Where(p => p.Home == home);

    /// <summary>The panel with <paramref name="id"/>, or null when none is registered.</summary>
    public WorkbenchPanel? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>Whether a panel with <paramref name="id"/> is registered.</summary>
    public bool Knows(string id) => _byId.ContainsKey(id);

    private static readonly IReadOnlySet<EditorView> NotVisual =
        new HashSet<EditorView> { EditorView.Code, EditorView.Blocks, EditorView.Circuit };
    private static readonly IReadOnlySet<EditorView> OnlyVisual = new HashSet<EditorView> { EditorView.Visual };

    /// <summary>The editor's own panels, in their default order (the app's registry; tests may build their own).</summary>
    public static WorkbenchPanelRegistry CreateDefault() => new(
    [
        new(WbPanelIds.Widgets, "VISUAL_PALETTE_TITLE", IconName.Grid, WbZone.Left, OnlyVisual),
        new(WbPanelIds.Design, "ED_TREE_DESIGN", IconName.Diagram3, WbZone.Left),
        new(WbPanelIds.Files, "EDITOR_FILES", IconName.Folder2Open, WbZone.Left, Home: WbPanelIds.Design),
        new(WbPanelIds.Resources, "ED_RESOURCES", IconName.Cpu, WbZone.Left, Home: WbPanelIds.Design),
        new(WbPanelIds.Inspector, "ED_INSPECTOR", IconName.LayoutSidebarReverse, WbZone.Right, NotVisual),
        new(WbPanelIds.Selection, "ED_SIGNAL", IconName.Cursor, WbZone.Right, NotVisual, WbPanelIds.Inspector),
        new(WbPanelIds.Problem, "ED_PROBLEM", IconName.XOctagon, WbZone.Right, NotVisual, WbPanelIds.Inspector),
        new(WbPanelIds.Simulation, "ED_SIMULATION", IconName.PlayCircle, WbZone.Right, NotVisual, WbPanelIds.Inspector),
        new(WbPanelIds.Stimuli, "ED_STIMULI", IconName.Sliders, WbZone.Right, NotVisual, WbPanelIds.Inspector),
        new(WbPanelIds.Steps, "ED_STEP_BY_STEP", IconName.SkipEnd, WbZone.Right, NotVisual, WbPanelIds.Inspector),
        new(WbPanelIds.VisualInspector, "VISUAL_INSPECTOR", IconName.LayoutSidebarReverse, WbZone.Right, OnlyVisual),
        new(WbPanelIds.Waves, "ED_WAVES", IconName.Activity, WbZone.Bottom),
        new(WbPanelIds.Problems, "ED_PROBLEMS", IconName.ExclamationTriangle, WbZone.Bottom),
        new(WbPanelIds.Output, "EDITOR_TAB_OUTPUT", IconName.Terminal, WbZone.Bottom),
    ]);
}
