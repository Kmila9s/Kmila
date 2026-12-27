using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Services.Workbench;

/// <summary>The ready-made arrangements of the workbench.</summary>
public enum WbPreset
{
    /// <summary>As the editor comes: the tree on the left, the inspector on the right, the timeline below.</summary>
    Factory,
    /// <summary>For writing code: no inspector beside the code and the blocks, a lower timeline.</summary>
    Write,
    /// <summary>For debugging: a tall timeline for the waves.</summary>
    Debug,
    /// <summary>For the Visual view: the widget inspector beside the waves, under the board.</summary>
    Visual,
    /// <summary>Only the canvas: every panel hidden in every view.</summary>
    Focus,
}

/// <summary>Builds the ready-made arrangements (always normalized against the registry).</summary>
public static class WorkbenchPresets
{
    /// <summary>The dictionary key of a preset's name.</summary>
    public static string TitleKey(WbPreset preset) => preset switch
    {
        WbPreset.Factory => "WB_PRESET_FACTORY",
        WbPreset.Write => "WB_PRESET_WRITE",
        WbPreset.Debug => "WB_PRESET_DEBUG",
        WbPreset.Visual => "WB_PRESET_VISUAL",
        _ => "WB_PRESET_FOCUS",
    };

    /// <summary>The arrangement <paramref name="preset"/> stands for.</summary>
    public static WorkbenchLayout Create(WbPreset preset, WorkbenchPanelRegistry registry)
    {
        // The factory layout is what Normalize builds from nothing: each panel in its default
        // zone, in the registry's order.
        var l = WorkbenchOps.Normalize(new WorkbenchLayout(), registry);
        switch (preset)
        {
            case WbPreset.Write:
                l.Hidden[EditorView.Code] = [WbPanelIds.Inspector];
                l.Hidden[EditorView.Blocks] = [WbPanelIds.Inspector];
                l.Sizes[WbZone.Bottom] = 0.22;
                break;
            case WbPreset.Debug:
                l.Sizes[WbZone.Bottom] = 0.45;
                l.Sizes[WbZone.Right] = 0.22;
                break;
            case WbPreset.Visual:
                l = WorkbenchOps.Move(l, WbPanelIds.VisualInspector, new WbDropPanel(WbPanelIds.Waves, WbEdge.End), registry);
                l.Sizes[WbZone.Bottom] = 0.36;
                break;
            case WbPreset.Focus:
                foreach (var view in Enum.GetValues<EditorView>())
                    l.Hidden[view] = registry.All.Where(p => p.In(view)).Select(p => p.Id).ToList();
                break;
        }
        return WorkbenchOps.Normalize(l, registry);
    }
}
