using System.Text.Json;
using System.Text.Json.Nodes;
using Kmila.Shared.Services.Ui;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Workbench;

/// <summary>
/// The arrangements the user saved under a name of their own (UI2-A7), next to the ready-made
/// ones: one preference (<see cref="PrefKey.WorkbenchNamed"/>) holding a JSON object, name to
/// arrangement. One that cannot be read is left out of <see cref="Names"/> and named in
/// <see cref="Unreadable"/>, so the view can say which and why (rule 25); the others still load, and
/// the unreadable one is written back as it was until the user removes it (never lost in silence).
/// </summary>
public sealed class WorkbenchNamedLayouts(UserPreferences prefs, WorkbenchPanelRegistry registry, ILogger<WorkbenchNamedLayouts> log)
{
    private Task? _load;
    private readonly SortedDictionary<string, WorkbenchLayout> _layouts = new(StringComparer.CurrentCultureIgnoreCase);
    // The entries that could not be read, as they were stored: written back untouched.
    private readonly Dictionary<string, JsonNode?> _kept = [];

    /// <summary>The names, in order.</summary>
    public IReadOnlyCollection<string> Names => _layouts.Keys;

    /// <summary>The saved arrangements that could not be read: their name (or the whole list's key) and why.</summary>
    public IReadOnlyList<(string Name, WorkbenchLayoutProblem Problem)> Unreadable { get; private set; } = [];

    /// <summary>Raised after the list changed.</summary>
    public event Action? Changed;

    /// <summary>Reads the list once. Idempotent.</summary>
    public Task LoadAsync() => _load ??= ReadAsync();

    /// <summary>The arrangement saved as <paramref name="name"/>, or null.</summary>
    public WorkbenchLayout? Get(string name) => _layouts.GetValueOrDefault(name);

    /// <summary>
    /// Saves <paramref name="layout"/> as <paramref name="name"/> (trimmed; an existing one of the
    /// same name is replaced). False when the device's storage did not take it (logged by SafeJs).
    /// </summary>
    public async Task<bool> SaveAsync(string name, WorkbenchLayout layout)
    {
        var key = name.Trim();
        if (key.Length == 0) throw new ArgumentException("An arrangement needs a name that is not blank.", nameof(name));
        await LoadAsync();
        _layouts[key] = layout;
        return await WriteAsync();
    }

    /// <summary>
    /// Removes the arrangement saved as <paramref name="name"/>, or, named by the list's key, a list that
    /// could not be read at all (the list is written again with what is left); false when storage did not take it.
    /// </summary>
    public async Task<bool> RemoveAsync(string name)
    {
        await LoadAsync();
        var removed = _layouts.Remove(name) | _kept.Remove(name) | Unreadable.Any(u => u.Name == name);
        if (removed) Unreadable = Unreadable.Where(u => u.Name != name).ToList();
        return !removed || await WriteAsync();
    }

    private async Task ReadAsync()
    {
        var json = await prefs.GetAsync(PrefKey.WorkbenchNamed);
        if (string.IsNullOrWhiteSpace(json)) return;
        var unreadable = new List<(string, WorkbenchLayoutProblem)>();
        try
        {
            if (JsonNode.Parse(json) is not JsonObject all)
                throw new JsonException("the list is not a JSON object of name → arrangement");
            foreach (var (name, node) in all)
            {
                var (layout, problem) = node is null
                    ? (null, new WorkbenchLayoutProblem(WorkbenchLayoutFailure.NotJson, "the arrangement is null"))
                    : WorkbenchLayoutJson.Read(node.ToJsonString(), registry);
                if (layout is not null) _layouts[name] = layout;
                else
                {
                    unreadable.Add((name, problem!));
                    _kept[name] = node?.DeepClone();
                }
            }
        }
        catch (JsonException ex)
        {
            // The whole list is broken: nothing can be kept apart; saving a new one replaces it.
            var at = JsonBreak.From(ex);
            unreadable.Add((PrefKey.WorkbenchNamed.Name, new WorkbenchLayoutProblem(WorkbenchLayoutFailure.NotJson, at.Reason, at.Line, at.Position)));
        }
        foreach (var (name, problem) in unreadable)
            log.LogWarning("The saved arrangement «{Name}» ({Key}) was left out: {Failure} at line {Line}, position {Position}: {Reason}.",
                name, PrefKey.WorkbenchNamed.Name, problem.Failure, problem.Line, problem.Position, problem.Reason);
        Unreadable = unreadable;
        Changed?.Invoke();
    }

    private async Task<bool> WriteAsync()
    {
        var all = new JsonObject();
        foreach (var (name, node) in _kept)
            all[name] = node?.DeepClone();
        foreach (var (name, layout) in _layouts)
            all[name] = JsonNode.Parse(WorkbenchLayoutJson.Write(layout));
        var written = await prefs.SetAsync(PrefKey.WorkbenchNamed, all.ToJsonString());
        Changed?.Invoke();
        return written;
    }
}
