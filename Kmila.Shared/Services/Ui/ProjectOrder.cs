using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Ui;

/// <summary>The order Inicio and Proyectos list projects in (UI1-F).</summary>
public static class ProjectOrder
{
    /// <summary>
    /// The projects the person opened last come first, in the order <paramref name="lastOpenedIds"/>
    /// gives (<see cref="RecentProjectsTracker"/>, most recent first); the rest follow, newest first.
    /// An id of a project that no longer exists is skipped.
    /// </summary>
    public static List<Project> LastOpenedFirst(IEnumerable<Project> projects, IReadOnlyList<int> lastOpenedIds)
    {
        var rank = new Dictionary<int, int>();
        for (var i = 0; i < lastOpenedIds.Count; i++) rank.TryAdd(lastOpenedIds[i], i);
        return projects
            .OrderBy(p => rank.TryGetValue(p.Id, out var r) ? r : int.MaxValue)
            .ThenByDescending(p => p.CreationTime)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
