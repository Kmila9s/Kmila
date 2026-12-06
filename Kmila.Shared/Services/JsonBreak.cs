using System.Text.Json;

namespace Kmila.Shared.Services;

/// <summary>
/// Where a <see cref="JsonException"/> says a JSON file breaks, counted as people count (line and
/// position from 1), with the parser's reason. The one reading of a JSON failure for the import
/// messages (rule 25): the .kmila package and the FPGA and language files of Settings.
/// </summary>
/// <param name="Line">The line where the JSON breaks, from 1.</param>
/// <param name="Position">The position in that line, from 1.</param>
/// <param name="Reason">The parser's reason, without its own location tail.</param>
public readonly record struct JsonBreak(long Line, long Position, string Reason)
{
    /// <summary>Reads the location and the reason of <paramref name="ex"/>.</summary>
    public static JsonBreak From(JsonException ex)
    {
        // JsonException counts lines and bytes from 0, and its message ends in its own location
        // tail, which would contradict the numbers shown: «… Path: $ | LineNumber: n | …» from
        // JsonSerializer, «… LineNumber: n | …» from JsonDocument.
        var tail = ex.Message.IndexOf(" LineNumber:", StringComparison.Ordinal);
        var reason = (tail > 0 ? ex.Message[..tail] : ex.Message).TrimEnd('|', '.', ' ');
        return new JsonBreak((ex.LineNumber ?? 0) + 1, (ex.BytePositionInLine ?? 0) + 1, reason);
    }
}
