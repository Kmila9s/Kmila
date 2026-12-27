using ModelContextProtocol;

namespace Kmila.Mcp;

/// <summary>
/// How a tool fails (rule 25): what happened, where (file:line:col for an analysis error) and why, with what to do
/// when it is known; a stack trace only with <c>KMILA_VERBOSE=1</c>. The message reaches the agent as the tool's error,
/// in the CLI's words (<see cref="Kmila.CLI.Cli.CliError"/>).
/// </summary>
internal static class ToolErrors
{
    /// <summary>A failure the caller can fix (a missing file, a bad argument): its message as given (the client already names the tool).</summary>
    public static McpException Usage(string message) => new(message);

    /// <summary>
    /// A tool's failure on <paramref name="file"/> (the design file being read, when known), worded as the CLI words it
    /// (<see cref="Kmila.CLI.Cli.CliError.Describe"/>, engine queue M13): an analysis error as <c>file:line:col: error [code]</c>,
    /// a failure the caller can act on with its message, Kmila's own with its type.
    /// </summary>
    public static McpException From(Exception ex, string? file = null) => ex switch
    {
        McpException mcp => mcp,
        Kmila.Shared.Services.Board.BoardHostException board => new McpException(board.Message, board),
        _ => new McpException(Kmila.CLI.Cli.CliError.Describe("", ex, file).TrimEnd(), ex),
    };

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
