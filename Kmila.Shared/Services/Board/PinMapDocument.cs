using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kmila.Shared.Services.Board;

/// <summary>
/// A pin map (<c>*.json</c> of KmilaHardware's format: <c>board</c>, <c>bindings</c>, <c>clock</c>, <c>blocks</c>) as the
/// «Placa» tab edits it (UI2-G2, P21). It edits the JSON in place, so what the tab does not show (displays, pulls, a
/// clock's pin…) is kept as written; the board's library validates the result (<see cref="IBoardHost.CheckMap"/>).
/// </summary>
public sealed class PinMapDocument
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly JsonObject _root;

    private PinMapDocument(JsonObject root) => _root = root;

    /// <summary>The map in <paramref name="json"/>, or why it is not one (null map).</summary>
    public static (PinMapDocument? Map, string? Error) Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json) is JsonObject root && root["board"] is JsonValue
                ? (new PinMapDocument(root), null)
                : (null, "it is not a pin map: it has no \"board\"");
        }
        catch (JsonException e)
        {
            return (null, $"it is not valid JSON: {e.Message}");
        }
    }

    /// <summary>Whether <paramref name="json"/> reads as a pin map (a JSON object with a <c>board</c>).</summary>
    public static bool IsPinMap(string? json) => json is not null && json.Contains("\"board\"", StringComparison.Ordinal) && Parse(json).Map is not null;

    /// <summary>The board's id.</summary>
    public string Board => _root["board"]?.GetValue<string>() ?? "";

    /// <summary>The bindings, in the map's order: the design's port (or one bit of it), the board pin and the direction.</summary>
    public IReadOnlyList<MapBinding> Bindings =>
        [.. (_root["bindings"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) =>
            new MapBinding(i, Text(b["port"]), Text(b["pin"]), Text(b["dir"])))];

    /// <summary>The clock: its port and its frequency in Hz (a timer clock), or null.</summary>
    public MapClockInfo? Clock => _root["clock"] is JsonObject c
        ? new MapClockInfo(Text(c["port"]), Text(c["source"]), Number(c["hz"]))
        : null;

    /// <summary>The blocks: each instance's pins by role (<c>u_uart</c> → <c>tx</c> → <c>GPIO4</c>).</summary>
    public IReadOnlyList<MapBlockPin> BlockPins =>
        [.. (_root["blocks"] as JsonObject ?? []).Where(b => b.Value is JsonObject)
            .SelectMany(b => ((JsonObject)b.Value!).Select(p => new MapBlockPin(b.Key, p.Key, Text(p.Value))))];

    /// <summary>Puts <paramref name="pin"/> on binding <paramref name="index"/>.</summary>
    public void SetBindingPin(int index, string pin)
    {
        if (_root["bindings"] is JsonArray a && index >= 0 && index < a.Count && a[index] is JsonObject b) b["pin"] = pin;
    }

    /// <summary>Puts <paramref name="pin"/> on <paramref name="role"/> of block <paramref name="instance"/>.</summary>
    public void SetBlockPin(string instance, string role, string pin)
    {
        var blocks = _root["blocks"] as JsonObject ?? (JsonObject)(_root["blocks"] = new JsonObject());
        var block = blocks[instance] as JsonObject ?? (JsonObject)(blocks[instance] = new JsonObject());
        block[role] = pin;
    }

    /// <summary>The timer clock's frequency, in Hz.</summary>
    public void SetClockHz(double hz)
    {
        if (_root["clock"] is JsonObject c) c["hz"] = hz;
    }

    /// <summary>The map as text, indented.</summary>
    public string ToText() => _root.ToJsonString(Indented) + "\n";

    /// <summary>
    /// A new map of <paramref name="design"/> on <paramref name="board"/>: a binding per bit of every port but the clock
    /// (pins to choose), the clock on the board's timer at 1 Hz, and every block instance with its pins to choose.
    /// </summary>
    public static PinMapDocument New(string board, BoardDesign design, IReadOnlyList<BoardBlockType> blockTypes, string? clock)
    {
        var bindings = new JsonArray();
        foreach (var p in design.Ports.Where(p => p.Name != clock))
            foreach (string port in p.Width == 1 ? [p.Name] : Enumerable.Range(p.Low, p.High - p.Low + 1).Select(i => $"{p.Name}[{i}]"))
                bindings.Add(new JsonObject { ["port"] = port, ["pin"] = "", ["dir"] = p.IsOutput && !p.IsInput ? "out" : "in" });
        var root = new JsonObject { ["board"] = board, ["bindings"] = bindings };
        if (clock is not null) root["clock"] = new JsonObject { ["port"] = clock, ["source"] = "timer", ["hz"] = 1.0 };
        var blocks = new JsonObject();
        foreach (var i in design.Instances)
            if (blockTypes.FirstOrDefault(t => t.Type == i.Unit) is { } type)
                blocks[i.Label] = new JsonObject(type.Pins.Select(p => KeyValuePair.Create(p.Role, (JsonNode?)JsonValue.Create(""))));
        if (blocks.Count > 0) root["blocks"] = blocks;
        return new PinMapDocument(root);
    }

    // A number as written in the file (a JsonElement) or as set here (a CLR int or double).
    // Kmila writes hz as a double; a map written by hand or by kmila-board reads as a JSON number, also a double.
    private static double? Number(JsonNode? node) => node is JsonValue v && v.TryGetValue(out double d) ? d : null;

    private static string Text(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : "";
}

/// <summary>A binding of a map: its position, the design's port (or bit), the board pin and its direction.</summary>
public sealed record MapBinding(int Index, string Port, string Pin, string Dir);

/// <summary>A map's clock: its port, its source (<c>timer</c>, <c>pin</c>…) and a timer's frequency.</summary>
public sealed record MapClockInfo(string Port, string Source, double? Hz);

/// <summary>A pin of a block in a map: the instance, the pin's role and the board pin.</summary>
public sealed record MapBlockPin(string Instance, string Role, string Pin);
