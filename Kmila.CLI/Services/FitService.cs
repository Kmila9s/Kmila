using Kmila.CLI.Simulation;
using Parser.Models;

namespace Kmila.CLI.Services;

/// <summary>The resources of a design against a device (<see cref="FitService"/>).</summary>
/// <param name="Entity">The top's name.</param>
/// <param name="Rows">One row per resource; empty when <paramref name="Failure"/> is set.</param>
/// <param name="HierarchyDiagnostics">What resolving the hierarchy reported (an instance it could not resolve, …).</param>
/// <param name="Failure">Why the resources could not be estimated (the design loaded), or null.</param>
public sealed record FitReport(string Entity, IReadOnlyList<ResourceReport.Row> Rows, IReadOnlyList<Diagnostic> HierarchyDiagnostics, Exception? Failure)
{
    /// <summary>True when any row exceeds the device's capacity.</summary>
    public bool OverBudget => ResourceReport.AnyOverBudget(Rows);
}

/// <summary>
/// The core of <c>kmila fit</c> (v3.3.2 E, engine queue M13), shared by the CLI and the MCP connector: the whole design —
/// a structural top counts its subtree, each child specialized by its generic map — mapped to the device's fabric (the
/// generic profile without one). Nothing is printed.
/// </summary>
public static class FitService
{
    /// <summary>The resources of <paramref name="entity"/> (the top file's name when null) from <paramref name="top"/> and <paramref name="extras"/>.</summary>
    /// <exception cref="Exception">The design does not load: the load's own failure (report it with <c>CliError</c>).</exception>
    public static FitReport Estimate(string top, IReadOnlyList<string> extras, string? entity,
        Interpreter.Synthesis.FabricProfile? fabric, Kmila.Shared.Models.FPGAResources? device, Kmila.Shared.Services.Board.IBoardHost? board = null)
    {
        using var loaded = DesignLoader.Load(top, extras, entity, board: board);
        // The hierarchy of the load itself: the sources are scanned once (v3.3.1 A2, S6).
        var hierarchy = Kmila.Frontend.DesignHierarchy.Of(loaded.Result, fabric);
        try
        {
            var used = hierarchy.HierarchicalOf(loaded.Top.Design);
            return new FitReport(loaded.Top.Name, ResourceReport.Build(used, device), hierarchy.Diagnostics, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var failure = new InvalidOperationException($"the resources of '{loaded.Top.Name}' could not be estimated: {ex.Message}", ex);
            return new FitReport(loaded.Top.Name, [], hierarchy.Diagnostics, failure);
        }
    }
}
