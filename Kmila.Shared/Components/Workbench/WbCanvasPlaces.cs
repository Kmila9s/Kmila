using Kmila.Shared.Services.Ui;

namespace Kmila.Shared.Components.Workbench;

/// <summary>
/// Where the canvas's views go (UI2-A6), handed by the workbench to the canvas. Wide, the canvas
/// covers the workbench and each view on show is placed in its box (inline CSS), so a second view
/// beside the first moves nothing out of its parent (Monaco, the blocks and the Visual keep their
/// state); narrow, the view fills the canvas as before (no style).
/// </summary>
/// <param name="Main">The main view.</param>
/// <param name="MainStyle">The main view's box, or null when the canvas is not placed.</param>
/// <param name="Beside">The view beside the main one, or none.</param>
/// <param name="BesideStyle">The second view's box.</param>
public sealed record WbCanvasPlaces(EditorView Main, string? MainStyle, EditorView? Beside, string? BesideStyle)
{
    /// <summary>The box of <paramref name="view"/>: its part of the canvas, or null (not placed, or not on show).</summary>
    public string? StyleOf(EditorView view) => view == Main ? MainStyle : view == Beside ? BesideStyle : null;
}
