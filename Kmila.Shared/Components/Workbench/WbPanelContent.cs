using Kmila.Shared.Services.Workbench;
using Microsoft.AspNetCore.Components;

namespace Kmila.Shared.Components.Workbench;

/// <summary>
/// What a workbench panel shows (UI2-A), given by the page that owns it: its body, what its
/// stack's header shows while it is the open tab, a badge for its tab (a count, a run's
/// progress), and the test ids its tab and its stack's tab list keep from before the workbench.
/// </summary>
/// <param name="Body">The panel's content.</param>
/// <param name="Actions">Controls for the header while the panel is open (the timeline's run status).</param>
/// <param name="Badge">Trailing content of the panel's tab.</param>
/// <param name="TabTestId">The test id of the panel's tab.</param>
/// <param name="StackTestId">The test id of the tab list of the stack that holds the panel.</param>
public sealed record WbPanelContent(RenderFragment Body, RenderFragment? Actions = null, RenderFragment? Badge = null,
                                    string? TabTestId = null, string? StackTestId = null);

/// <summary>A panel on show with its content, in the order the workbench draws them.</summary>
public sealed record WbShownPanel(WorkbenchPanel Panel, WbPanelContent Content);
