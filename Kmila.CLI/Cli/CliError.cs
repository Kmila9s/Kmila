using Parser.Models;

namespace Kmila.CLI.Cli;

/// <summary>
/// The one way a <c>kmila</c> command reports its failure (v3.2.4 J5): an analysis error as
/// <c>kmila check</c> writes it (<c>file:line:col: error [code]: reason</c>, the column placed on
/// the offending name), a failure the user can act on (a missing file, a bad option) with its
/// message, and Kmila's own unexpected failure with its type — the stack only with
/// <c>KMILA_VERBOSE=1</c>.
/// </summary>
internal static class CliError
{
    /// <summary>Writes the failure of <c>kmila <paramref name="command"/></c>; <paramref name="file"/> is the design file being read, when known.</summary>
    public static void Write(string command, Exception ex, string? file = null)
    {
        string prefix = string.IsNullOrEmpty(command) ? "kmila" : $"kmila {command}";
        switch (ex)
        {
            case Kmila.Frontend.DesignLoadException load:
                // A failed load reads as the failure itself (the App shows its diagnostics instead).
                Write(command, load.InnerException!, file);
                break;
            case ParserException or ISourcePosition:
                string? text = null;
                if (file is not null && File.Exists(file))
                {
                    // Only to place the column on the offending name; without it the line still is.
                    try { text = File.ReadAllText(file); }
                    catch (Exception read) when (read is IOException or UnauthorizedAccessException) { text = null; }
                }
                Console.Error.WriteLine(Diagnostic.Describe(ex, file ?? "design", text));
                break;
            case IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException:
                Console.Error.WriteLine($"{prefix}: {ex.Message}");
                // Where it came from, for a report (the message is the user's; the trace is the log's).
                if (Environment.GetEnvironmentVariable("KMILA_VERBOSE") == "1") Console.Error.WriteLine(ex.StackTrace);
                break;
            default:
                Console.Error.WriteLine($"{prefix}: internal error: {ex.GetType().Name}: {ex.Message}");
                if (Environment.GetEnvironmentVariable("KMILA_VERBOSE") == "1") Console.Error.WriteLine(ex.StackTrace);
                else Console.Error.WriteLine($"{prefix}: set KMILA_VERBOSE=1 to see where it failed, and please report it");
                break;
        }
    }
}
