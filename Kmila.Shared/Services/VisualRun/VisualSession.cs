using Interpreter.Engine;
using Interpreter.Vhdl.Analysis;

namespace Kmila.Shared.Services.VisualRun;

/// <summary>
/// What the Visual editor's side panels (the widget palette and the inspector) read from the
/// canvas and ask of it (UI2-A3). The Visual panel is the host: it keeps the canvas file, the
/// selection and the run, and every change goes through it, whether the side panels are its own
/// drawers or panels of the editor's workbench.
/// </summary>
public interface IVisualSessionHost
{
    /// <summary>The canvas file being edited.</summary>
    KvizDoc Doc { get; }

    /// <summary>The selected widget, or none.</summary>
    KvizComponent? Selected { get; }

    /// <summary>The design's top entity (its ports are what widgets connect to), or none.</summary>
    Entity? Entity { get; }

    /// <summary>The design runs: widgets cannot be added, removed or rewired.</summary>
    bool Running { get; }

    /// <summary>A port's live value while the design runs; null when it is stopped.</summary>
    Func<string, string>? LiveValue { get; }

    /// <summary>What the canvas says when it has no widgets.</summary>
    string EmptyHint { get; }

    /// <summary>Adds a widget of <paramref name="widgetType"/> at its kind's place and selects it.</summary>
    void AddWidget(string widgetType);

    /// <summary>A palette chip started being dragged towards the canvas.</summary>
    void BeginWidgetDrag(string widgetType);

    /// <summary>The palette chip's drag ended (dropped or not).</summary>
    void EndWidgetDrag();

    /// <summary>The selected widget's connections or settings changed: undo, re-fit and save.</summary>
    void Edited();

    /// <summary>Removes the selected widget.</summary>
    void RemoveSelected();

    /// <summary>Clears the selection.</summary>
    void Deselect();

    /// <summary>Selects <paramref name="widget"/> and brings it into view.</summary>
    Task PickAsync(KvizComponent widget);

    /// <summary>A switch's default position changed: its live position follows it again.</summary>
    void SwitchDefaultChanged(string widgetId);
}

/// <summary>
/// The link between the Visual panel and the side panels drawn elsewhere (UI2-A3): the panel
/// attaches itself as the host and says when its state changed; the side panels draw from the
/// host and redraw on <see cref="Changed"/>. One per editor page (the editor creates it), so
/// nothing of one page's canvas reaches another.
/// </summary>
public sealed class VisualSession
{
    /// <summary>The Visual panel on show, or none (the Visual view was not opened yet).</summary>
    public IVisualSessionHost? Host { get; private set; }

    /// <summary>The host's state changed: the side panels draw again.</summary>
    public event Action? Changed;

    /// <summary>The host wants the inspector seen (a widget was just added: connecting it is next).</summary>
    public event Action? InspectorWanted;

    /// <summary>Makes <paramref name="host"/> the panel the side panels follow.</summary>
    public void Attach(IVisualSessionHost host)
    {
        Host = host;
        Changed?.Invoke();
    }

    /// <summary>Lets go of <paramref name="host"/> if it is the one attached.</summary>
    public void Detach(IVisualSessionHost host)
    {
        if (!ReferenceEquals(Host, host)) return;
        Host = null;
        Changed?.Invoke();
    }

    /// <summary>Tells the side panels the host's state changed.</summary>
    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>Asks for the inspector to be seen.</summary>
    public void WantInspector() => InspectorWanted?.Invoke();
}
