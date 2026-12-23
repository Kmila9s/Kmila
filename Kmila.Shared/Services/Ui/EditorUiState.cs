using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Ui;

/// <summary>What the editor's canvas shows.</summary>
public enum EditorView
{
    /// <summary>The source code (Monaco).</summary>
    Code,
    /// <summary>The block editor.</summary>
    Blocks,
    /// <summary>The schematic and the control flow (Advanced only).</summary>
    Circuit,
    /// <summary>The Visual editor (widgets on a board).</summary>
    Visual,
    /// <summary>The board (UI2-G2, P21): pin map, blocks and the FPGA of a connected board. Desktop hosts only.</summary>
    Board,
}

/// <summary>The panels of the editor's timeline.</summary>
public enum TimelineTab
{
    /// <summary>The waveforms.</summary>
    Waves,
    /// <summary>The problems of the last build (Advanced only).</summary>
    Problems,
    /// <summary>The build and run log (Advanced only).</summary>
    Output,
}

/// <summary>
/// The tabs of the editor's old bottom dock. They live on only as the values of
/// <c>?tab=</c> links and of <see cref="AppSettings.KEY_DEFAULT_DOCK_TAB"/>, which
/// <see cref="EditorUiState.RevealAsync"/> sends to their new place. Values are only ever
/// appended, so stored numbers keep parsing.
/// </summary>
public enum EditorTab
{
    /// <summary>Parsed entities: now the design tree (Advanced).</summary>
    Entities,
    /// <summary>The schematic: now the Circuit view.</summary>
    Schematic,
    /// <summary>The control flow: now the Circuit view.</summary>
    Flow,
    /// <summary>The input ports: now the inspector's Stimuli.</summary>
    Ports,
    /// <summary>The waveforms: now the timeline's Waves.</summary>
    Waveforms,
    /// <summary>Saved runs: now the timeline's run picker.</summary>
    Runs,
    /// <summary>Project files: now the design tree.</summary>
    Files,
    /// <summary>The build and run log: now the timeline's Output.</summary>
    Output,
    /// <summary>Source control: now ⋯ › Source control.</summary>
    SourceControl,
}

/// <summary>
/// The interface state of the open editor (UI1; replaces EditorDockState; the plan calls it
/// EditorSession, the name of the stored tab session in Models, which EditorSessionStore keeps): which view the canvas shows,
/// which timeline panel is open and whether it is folded, and which drawers are open on narrow
/// screens. The editor page drives it (it also owns the waveform); its parts read it and ask
/// for changes through it.
/// </summary>
public sealed class EditorUiState(UserPreferences prefs, UiModeState mode, Workbench.WorkbenchState workbench)
{
    private bool _foldLoaded;

    private EditorView? _focused;

    /// <summary>What the canvas shows (the view the top bar picks; with a second view beside it, the main one).</summary>
    public EditorView View { get; private set; } = EditorView.Code;

    /// <summary>
    /// The view shown beside <see cref="View"/> (UI2-A6), or none: only where the workbench lays
    /// out zones (Advanced, wide enough), as the arrangement says.
    /// </summary>
    public EditorView? Beside => workbench.Zoned ? Workbench.WorkbenchOps.BesideOf(workbench.Layout, View) : null;

    /// <summary>
    /// The view the user works in: what Run, Check and Save act on and sync from. With one view
    /// on show, that one; with two, the one last clicked or focused.
    /// </summary>
    public EditorView Focused => _focused is { } f && Shows(f) ? f : View;

    /// <summary>Whether <paramref name="view"/> is on show (the main view or the one beside it).</summary>
    public bool Shows(EditorView view) => view == View || view == Beside;

    /// <summary>
    /// The open timeline panel: of the three, the one used last (the workbench keeps that, so a
    /// panel moved out of the bottom still opens where it is).
    /// </summary>
    public TimelineTab Tab => TabOf(workbench.Active(TimelinePanels));

    private static readonly string[] TimelinePanels =
        [Workbench.WbPanelIds.Waves, Workbench.WbPanelIds.Problems, Workbench.WbPanelIds.Output];

    /// <summary>The workbench panel of a timeline tab.</summary>
    public static string PanelOf(TimelineTab tab) => tab switch
    {
        TimelineTab.Problems => Workbench.WbPanelIds.Problems,
        TimelineTab.Output => Workbench.WbPanelIds.Output,
        _ => Workbench.WbPanelIds.Waves,
    };

    private static TimelineTab TabOf(string panel) => panel switch
    {
        Workbench.WbPanelIds.Problems => TimelineTab.Problems,
        Workbench.WbPanelIds.Output => TimelineTab.Output,
        _ => TimelineTab.Waves,
    };

    /// <summary>The timeline shows only its header.</summary>
    public bool Folded { get; private set; }

    /// <summary>The design tree's drawer is open (phones; on wider screens it is a column).</summary>
    public bool TreeOpen { get; private set; }

    /// <summary>The inspector's drawer is open (tablets and phones; on wide screens it is a column).</summary>
    public bool InspectorOpen { get; private set; }

    /// <summary>The source-control drawer is open.</summary>
    public bool SourceControlOpen { get; private set; }

    /// <summary>The inspector's simulation settings are being edited (instead of summarized).</summary>
    public bool EditingSimulation { get; private set; }

    /// <summary>Raised after any layout state changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the stored fold state once; call after the first render.</summary>
    public async Task InitializeAsync()
    {
        if (_foldLoaded) return;
        _foldLoaded = true;
        var folded = await prefs.GetAsync(PrefKey.TimelineFolded) == "1";
        if (folded == Folded) return;
        Folded = folded;
        Changed?.Invoke();
    }

    /// <summary>Records the canvas view. The editor page switches it (it syncs code and blocks first).</summary>
    public void SetView(EditorView view)
    {
        if (view == View) return;
        View = view;
        _focused = view;
        Changed?.Invoke();
    }

    /// <summary>Records the view the user works in, of the two on show (the editor page syncs code and blocks first).</summary>
    public void SetFocused(EditorView view)
    {
        if (view == Focused || !Shows(view)) return;
        _focused = view;
        Changed?.Invoke();
    }

    /// <summary>
    /// Opens a timeline panel: it becomes its stack's open tab wherever it is, and the bottom zone
    /// unfolds when the panel is there (or in the narrow layout, where it always is).
    /// </summary>
    public void ShowTab(TimelineTab tab)
    {
        var panel = PanelOf(tab);
        var inBottom = Workbench.WorkbenchOps.Locate(workbench.Layout, panel)?.Zone is null or Workbench.WbZone.Bottom;
        if (tab == Tab && !(Folded && inBottom)) return;
        workbench.Reveal(panel);
        if (Folded && inBottom) _ = SetFoldedAsync(false);
        Changed?.Invoke();
    }

    /// <summary>
    /// Folds or unfolds the timeline. The user's choice is remembered on this device; a fold the
    /// layout makes for its own sake (<paramref name="remember"/> false) is not.
    /// </summary>
    public async Task SetFoldedAsync(bool folded, bool remember = true)
    {
        if (folded == Folded) return;
        Folded = folded;
        Changed?.Invoke();
        if (remember) await prefs.SetAsync(PrefKey.TimelineFolded, folded ? "1" : "0");
    }

    /// <summary>Opens or closes the design tree's drawer.</summary>
    public void SetTreeOpen(bool open)
    {
        if (open == TreeOpen) return;
        TreeOpen = open;
        if (open) InspectorOpen = false;
        Changed?.Invoke();
    }

    /// <summary>Opens or closes the inspector's drawer.</summary>
    public void SetInspectorOpen(bool open)
    {
        if (open == InspectorOpen) return;
        InspectorOpen = open;
        if (open) TreeOpen = false;
        Changed?.Invoke();
    }

    /// <summary>Opens or closes the source-control drawer.</summary>
    public void SetSourceControlOpen(bool open)
    {
        if (open == SourceControlOpen) return;
        SourceControlOpen = open;
        Changed?.Invoke();
    }

    /// <summary>Switches the inspector's simulation section between its summary and its form.</summary>
    public void SetEditingSimulation(bool editing)
    {
        if (editing == EditingSimulation) return;
        EditingSimulation = editing;
        Changed?.Invoke();
    }

    /// <summary>
    /// Sends an old dock tab (a <c>?tab=</c> link or the stored default) to its new place.
    /// A place that exists only in Advanced switches the interface to Advanced when
    /// <paramref name="switchMode"/> (a link asked for it); otherwise (the stored default, read
    /// on every open) it is skipped in Simple, so a setting never changes the user's mode.
    /// Returns the canvas view to switch to, when the place is a view.
    /// </summary>
    public async Task<EditorView?> RevealAsync(EditorTab legacy, bool switchMode)
    {
        if (legacy is not (EditorTab.Waveforms or EditorTab.Files) && !mode.IsAdvanced)
        {
            if (!switchMode) return null;
            await mode.SetAsync(UiMode.Advanced);
        }
        switch (legacy)
        {
            case EditorTab.Schematic:
            case EditorTab.Flow:
                return EditorView.Circuit;
            case EditorTab.Entities:
            case EditorTab.Files:
                SetTreeOpen(true);
                break;
            case EditorTab.Ports:
                SetInspectorOpen(true);
                break;
            case EditorTab.Waveforms:
            case EditorTab.Runs:
                ShowTab(TimelineTab.Waves);
                break;
            case EditorTab.Output:
                ShowTab(TimelineTab.Output);
                break;
            case EditorTab.SourceControl:
                SetSourceControlOpen(true);
                break;
        }
        return null;
    }

    /// <summary>
    /// Back to the defaults for a newly opened project. The fold state is the user's and stays;
    /// the waveform is the editor page's to restore or clear (a run may still be in flight).
    /// </summary>
    public void Reset()
    {
        View = EditorView.Code;
        workbench.Reveal(Workbench.WbPanelIds.Waves);
        TreeOpen = InspectorOpen = SourceControlOpen = EditingSimulation = false;
        Changed?.Invoke();
    }
}
