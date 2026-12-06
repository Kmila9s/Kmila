namespace Kmila.Shared.Models;

/// <summary>Where a student stands with one module or track of the Learn catalog (UI1-G).</summary>
public enum LearnCardState
{
    /// <summary>Not started, and some module worth finishing first is not done yet.</summary>
    NotStarted,
    /// <summary>Not started, and every module worth finishing first is done (or there is none).</summary>
    Ready,
    /// <summary>Some lessons done.</summary>
    InProgress,
    /// <summary>Every lesson done.</summary>
    Done,
}

/// <summary>A module worth finishing before another one, as the catalog's map shows it.</summary>
/// <param name="ModuleId">The required module.</param>
/// <param name="Title">Its title in the interface language.</param>
/// <param name="Met">Whether all its lessons are done.</param>
public sealed record LearnRequirement(string ModuleId, string Title, bool Met)
{
    /// <summary>The id of the required module's card on the page.</summary>
    public string AnchorId => LearnMap.AnchorOf(ModuleId);
}

/// <summary>A link to a neighbouring lesson (the footer's previous and next).</summary>
public sealed record LessonLink(string Href, string Title);

/// <summary>
/// The rules of the Learn catalog's map (UI1-G): a module's state from its progress and its
/// prerequisites (<see cref="LessonModule.Requires"/>), and the checks of those prerequisites.
/// Prerequisites are advice: no module is ever locked.
/// </summary>
public static class LearnMap
{
    /// <summary>The id of a module's card, the target of the «requires» links.</summary>
    public static string AnchorOf(string moduleId) => "mod-" + moduleId;

    /// <summary>The state of a module with <paramref name="done"/> of <paramref name="total"/> lessons done.</summary>
    public static LearnCardState StateOf(int done, int total, bool requirementsMet) =>
        total > 0 && done >= total ? LearnCardState.Done
        : done > 0 ? LearnCardState.InProgress
        : requirementsMet ? LearnCardState.Ready
        : LearnCardState.NotStarted;

    /// <summary>
    /// The step of each module on the map, by id: 1 for a module that requires nothing, otherwise
    /// one more than the latest step among the modules it requires, so a module never sits beside
    /// or before one it needs. A broken prerequisite (an unknown id, the module itself, or one that
    /// closes a cycle) does not count here; <see cref="Check"/> names it.
    /// </summary>
    public static IReadOnlyDictionary<string, int> StepsOf(IReadOnlyList<LessonModule> modules)
    {
        var byId = modules.ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
        var steps = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int Step(LessonModule m)
        {
            if (steps.TryGetValue(m.Id, out var known)) return known;
            visiting.Add(m.Id);
            var step = 1;
            foreach (var r in m.Requires)
                if (byId.TryGetValue(r, out var required) && !visiting.Contains(required.Id))
                    step = Math.Max(step, Step(required) + 1);
            visiting.Remove(m.Id);
            steps[m.Id] = step;
            return step;
        }
        foreach (var m in modules) Step(m);
        return steps;
    }

    /// <summary>
    /// Problems in the manifest's prerequisites, one line each with the module and what is wrong
    /// (rule 25): an id that names no module, a module that requires itself, or a cycle.
    /// Empty when the map is sound.
    /// </summary>
    public static IReadOnlyList<string> Check(IReadOnlyList<LessonModule> modules)
    {
        var problems = new List<string>();
        var byId = modules.ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var m in modules)
            foreach (var r in m.Requires)
            {
                if (string.Equals(r, m.Id, StringComparison.OrdinalIgnoreCase))
                    problems.Add($"module «{m.Id}» requires itself");
                else if (!byId.ContainsKey(r))
                    problems.Add($"module «{m.Id}» requires «{r}», which is not a module of the manifest");
            }

        // A cycle would leave every module in it waiting for another one forever.
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 1 visiting, 2 done
        var path = new List<string>();
        void Visit(LessonModule m)
        {
            if (state.TryGetValue(m.Id, out var s))
            {
                if (s == 1)
                {
                    var start = path.FindIndex(id => string.Equals(id, m.Id, StringComparison.OrdinalIgnoreCase));
                    problems.Add($"prerequisite cycle: {string.Join(" → ", path.Skip(start).Append(m.Id))}");
                }
                return;
            }
            state[m.Id] = 1;
            path.Add(m.Id);
            foreach (var r in m.Requires)
                if (byId.TryGetValue(r, out var next) && !string.Equals(r, m.Id, StringComparison.OrdinalIgnoreCase))
                    Visit(next);
            path.RemoveAt(path.Count - 1);
            state[m.Id] = 2;
        }
        foreach (var m in modules) Visit(m);
        return problems;
    }
}
