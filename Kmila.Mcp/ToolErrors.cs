using ModelContextProtocol;
using Parser.Models;

namespace Kmila.Mcp;

/// <summary>
/// How a tool fails (rule 25): what happened, where (file:line:col for an analysis error) and why, with what to do
/// when it is known; never a stack trace. The message reaches the agent as the tool's error. It follows the CLI's
/// own rule (<c>CliError</c>, internal to the CLI: engine queue M13 asks for one shared form).
/// </summary>
internal static class ToolErrors
{
    /// <summary>A failure the caller can fix (a missing file, a bad argument): its message as given (the client already names the tool).</summary>
    public static McpException Usage(string message) => new(message);

    /// <summary>A tool's failure on <paramref name="file"/> (the design file being read, when known).</summary>
    public static McpException From(Exception ex, string? file = null) => ex switch
    {
        McpException mcp => mcp,
        Kmila.Shared.Services.Board.BoardHostException board => new McpException(board.Message, board),
        Kmila.Frontend.DesignLoadException { InnerException: { } inner } => From(inner, file),
        ParserException or ISourcePosition => new McpException(Diagnostic.Describe(ex, file ?? "design", TextOf(file)), ex),
        IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException
            or NotSupportedException or FormatException => new McpException(ex.Message, ex),
        _ => new McpException(
            $"internal error in Kmila: {ex.GetType().Name}: {ex.Message}. The server's log (its standard error) " +
            "has where it failed; please report it.", ex),
    };

    // Only to place the column on the offending name; without the text the line still is.
    private static string? TextOf(string? file)
    {
        if (file is null || !File.Exists(file)) return null;
        try { return File.ReadAllText(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[kmila-mcp] could not read '{file}' to place the error's column: {ex.Message}");
            return null;
        }
    }

    /// <summary>The FPGA model <paramref name="model"/>, or a usage error that says where the models are listed.</summary>
    public static Kmila.Shared.Models.FPGA Fpga(string model) => Kmila.CLI.Simulation.FpgaResolver.Load(model)
        ?? throw Usage($"unknown FPGA '{model}'; kmila_list_fpgas lists the models");

    /// <summary>
    /// The absolute path of each of <paramref name="files"/> (relative paths are from the server's working folder),
    /// or a usage error naming the first that does not exist.
    /// </summary>
    public static List<string> ExistingFiles(IEnumerable<string?> files)
    {
        var paths = new List<string>();
        foreach (var f in files)
        {
            if (string.IsNullOrWhiteSpace(f)) continue;
            var full = Path.GetFullPath(f);
            if (!File.Exists(full))
                throw Usage($"file not found: '{full}' (relative paths are from {Environment.CurrentDirectory}); give an existing HDL file");
            if (!paths.Contains(full, StringComparer.Ordinal)) paths.Add(full);
        }
        return paths;
    }
}
