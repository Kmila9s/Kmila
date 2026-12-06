using Kmila.Shared.Services.Ui;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Workbench;

/// <summary>
/// The editor workbench's state in Advanced (UI2-A): the saved arrangement, the draft the user is
/// shaping (temporary until «Guardar acomodo»: opening a project goes back to what is saved),
/// and what belongs to the session only — which tab each stack shows (the panel used last) and
/// the maximized panel. Every change of the arrangement goes through <see cref="Apply"/> with an
/// operation of <see cref="WorkbenchOps"/>.
/// </summary>
public sealed class WorkbenchState(UserPreferences prefs, WorkbenchPanelRegistry registry, ILogger<WorkbenchState> log)
{
    private bool _initialized;
    private readonly List<string> _recent = [];

    /// <summary>The panels the workbench knows.</summary>
    public WorkbenchPanelRegistry Registry => registry;

    /// <summary>The arrangement last saved (or the factory one).</summary>
    public WorkbenchLayout Saved { get; private set; } = WorkbenchPresets.Create(WbPreset.Factory, registry);

    /// <summary>The arrangement on show: the saved one, or the draft being shaped.</summary>
    public WorkbenchLayout Layout { get; private set; } = WorkbenchPresets.Create(WbPreset.Factory, registry);

    /// <summary>The arrangement on show differs from the saved one.</summary>
    public bool IsDirty => !WorkbenchLayoutJson.Same(Layout, Saved);

    /// <summary>The panel filling the workbench, or none.</summary>
    public string? Maximized { get; private set; }

    /// <summary>
    /// Why the saved arrangement could not be used (the factory one is on show instead), for the
    /// editor to tell the user; null when it was read or there was none.
    /// </summary>
    public WorkbenchLayoutProblem? LoadProblem { get; private set; }

    /// <summary>
    /// The workbench lays out zones (Advanced, wide enough) rather than the fixed drawers: the
    /// editor hands it the panels that only live in zones (the Visual's palette and inspector).
    /// </summary>
    public bool Zoned { get; private set; }

    /// <summary>Raised after anything here changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the saved arrangement once. Idempotent.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        var json = await prefs.GetAsync(PrefKey.Workbench);
        if (!string.IsNullOrWhiteSpace(json))
        {
            var (layout, problem) = WorkbenchLayoutJson.Read(json, registry);
            if (layout is not null) Saved = layout;
            else
            {
                LoadProblem = problem;
                log.LogWarning("The saved workbench arrangement ({Key}) was not used: {Failure} at line {Line}, position {Position}: {Reason}. The factory arrangement is on show.",
                    PrefKey.Workbench.Name, problem!.Failure, problem.Line, problem.Position, problem.Reason);
            }
        }
        Layout = Saved;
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

    /// <summary>Saves the arrangement on show for every project.</summary>
    public async Task SaveGlobalAsync()
    {
        await prefs.SetAsync(PrefKey.Workbench, WorkbenchLayoutJson.Write(Layout));
        Saved = Layout;
        LoadProblem = null;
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
