using Parser.Models;
using Interpreter.Engine.Models;

namespace Kmila.CLI.Cli;

/// <summary>
/// The one way a <c>kmila</c> command reports its failure (v3.2.4 J5): an analysis error as
/// <c>kmila check</c> writes it (<c>file:line:col: error [code]: reason</c>, the column placed on
/// the offending name), a failure the user can act on (a missing file, a bad option) with its
/// message, and Kmila's own unexpected failure with its type — the stack only with
/// <c>KMILA_VERBOSE=1</c>.
/// </summary>
public static class CliError
{
    /// <summary>Writes the failure of <c>kmila <paramref name="command"/></c>; <paramref name="file"/> is the design file being read, when known.</summary>
    public static void Write(string command, Exception ex, string? file = null) => Console.Error.Write(Describe(command, ex, file));

    /// <summary>
    /// The text <see cref="Write"/> writes, one line per entry, each ending in a newline (v3.3.2 E, engine queue M13: another
    /// head, such as the MCP connector, reports a failure the same way). <paramref name="verbose"/> adds the stack (default:
    /// <c>KMILA_VERBOSE=1</c>).
    /// </summary>
    public static string Describe(string command, Exception ex, string? file = null, bool? verbose = null)
    {
        bool showStack = verbose ?? Environment.GetEnvironmentVariable("KMILA_VERBOSE") == "1";
        string prefix = string.IsNullOrEmpty(command) ? "kmila" : $"kmila {command}";
        var text = new System.Text.StringBuilder();
        switch (ex)
        {
            case Kmila.Frontend.DesignLoadException load:
                // A failed load reads as the failure itself (the App shows its diagnostics instead).
                return Describe(command, load.InnerException!, file, verbose);
            case ParserException or ISourcePosition:
                string? source = null;
                if (file is not null && File.Exists(file))
                {
                    // Only to place the column on the offending name; without it the line still is.
                    try { source = File.ReadAllText(file); }
                    catch (Exception read) when (read is IOException or UnauthorizedAccessException) { source = null; }
                }
                text.AppendLine(Diagnostic.Describe(ex, file ?? "design", source));
                break;
            case IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException:
                text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{prefix}: {ex.Message}");
                // Where it came from, for a report (the message is the user's; the trace is the log's).
                if (showStack) text.AppendLine(ex.StackTrace);
                break;
            default:
                text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{prefix}: internal error: {ex.GetType().Name}: {ex.Message}");
                if (showStack) text.AppendLine(ex.StackTrace);
                else text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{prefix}: set KMILA_VERBOSE=1 to see where it failed, and please report it");
                break;
        }
        return text.ToString();
    }
}
