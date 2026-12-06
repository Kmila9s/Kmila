using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kmila.Shared.Services.Workbench;

/// <summary>Why a stored layout could not be used.</summary>
public enum WorkbenchLayoutFailure
{
    /// <summary>The text is not JSON, or not a layout.</summary>
    NotJson,
    /// <summary>The layout was written by a newer Kmila.</summary>
    NewerVersion,
}

/// <summary>
/// Why a stored layout was not used (rule 25): the reason, and for broken JSON the line and the
/// position where it breaks, so the notice can say where the file is wrong and what to do.
/// </summary>
/// <param name="Failure">The kind of failure.</param>
/// <param name="Reason">The parser's reason, or what was found.</param>
/// <param name="Line">The line where the JSON breaks, from 1 (0 when not a JSON break).</param>
/// <param name="Position">The position in that line, from 1 (0 when not a JSON break).</param>
public sealed record WorkbenchLayoutProblem(WorkbenchLayoutFailure Failure, string Reason, long Line = 0, long Position = 0);

/// <summary>
/// The one reader and writer of <see cref="WorkbenchLayout"/> as JSON: the user's global layout,
/// the project's <c>.kmila-layout.json</c> and the user's named layouts. What it reads is
/// normalized against the registry, so a layout from an older or newer set of panels still opens.
/// </summary>
public static class WorkbenchLayoutJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        // A hand-edited file may put "kind" anywhere in a node.
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The layout as JSON (indented: a project's file is read by people too).</summary>
    public static string Write(WorkbenchLayout layout) => JsonSerializer.Serialize(layout, Options);

    /// <summary>
    /// Reads a layout. Returns the normalized layout, or null and the reason it cannot be used.
    /// </summary>
    public static (WorkbenchLayout? Layout, WorkbenchLayoutProblem? Problem) Read(string json, WorkbenchPanelRegistry registry)
    {
        WorkbenchLayout? layout;
        try
        {
            layout = JsonSerializer.Deserialize<WorkbenchLayout>(json, Options);
        }
        catch (JsonException ex)
        {
            var at = JsonBreak.From(ex);
            return (null, new WorkbenchLayoutProblem(WorkbenchLayoutFailure.NotJson, at.Reason, at.Line, at.Position));
        }
        catch (NotSupportedException ex)
        {
            // An unknown "kind" or a shape System.Text.Json cannot build: not a layout this
            // build can read; the message names the type or the member.
            return (null, new WorkbenchLayoutProblem(WorkbenchLayoutFailure.NotJson, ex.Message));
        }
        if (layout is null)
            return (null, new WorkbenchLayoutProblem(WorkbenchLayoutFailure.NotJson, "the file holds «null», not a layout"));
        if (layout.Version > WorkbenchLayout.CurrentVersion)
            return (null, new WorkbenchLayoutProblem(WorkbenchLayoutFailure.NewerVersion,
                $"format {layout.Version}; this Kmila reads up to {WorkbenchLayout.CurrentVersion}"));
        return (WorkbenchOps.Normalize(layout, registry), null);
    }

    /// <summary>A deep copy (layouts are changed only on copies, so a draft never touches what is saved).</summary>
    public static WorkbenchLayout Clone(WorkbenchLayout layout) =>
        JsonSerializer.Deserialize<WorkbenchLayout>(JsonSerializer.Serialize(layout, Options), Options)!;

    /// <summary>Whether two layouts arrange the workbench the same way.</summary>
    public static bool Same(WorkbenchLayout a, WorkbenchLayout b) => Write(a) == Write(b);
}
